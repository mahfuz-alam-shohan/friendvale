#!/usr/bin/env python3
"""What our shaders cost the test phone's graphics chip (Mali-G52), counted by the chip's open-source compiler.

    tools/mali/setup.sh                 once: builds the compiler (five minutes)
    tools/mali/cycles.py                every surface in limits.json against its limit; exit 1 when one is over
    tools/mali/cycles.py Building Car   only those shaders
    tools/mali/cycles.py --at <commit>  the same table for an older commit (to see what a change costs)

Numbers are cycles of one shader core for one dot. The phone has two cores at 0.95 GHz or so: one cycle more on every dot of the
1604 x 720 picture is about 0.6 ms, and more where surfaces lie over each other. The dearest of the units counts, since they work side
by side: arithmetic, texture reads, varyings. "half" says whether the chip can keep only half as many dots in work, because the
shader holds more than 32 values at once; that is as dear as a surface over its limit and fails too ("half": true in limits.json lets it). Unity's and Arm's own compilers differ a little: trust the comparison, not the last digit.

A branch counts only on the way a dot really takes. limits.json says for each surface which way that is ("take": the condition as it
stands behind UNITY_BRANCH if, and whether it is true there; "before": the same for older commits).
"""
import json, os, re, subprocess, sys, tempfile
HERE = os.path.dirname(os.path.abspath(__file__)); ROOT = os.path.dirname(os.path.dirname(HERE))
MALI = os.environ.get('MALI', os.path.expanduser('~/.cache/friendvale-mali'))


def read(path, at):
    if at: return subprocess.run(['git', '-C', ROOT, 'show', f'{at}:{path}'], capture_output=True, text=True, check=True).stdout
    return open(os.path.join(ROOT, path)).read()


def source(path, at, take):
    """One HLSL text of the shader's forward pass, its includes and the stand-ins for Unity's own library."""
    s = read(path, at)
    shared = re.findall(r'HLSLINCLUDE(.*?)ENDHLSL', s, re.S)
    lit = [p for p in re.findall(r'Pass\s*\{(.*?ENDHLSL)', s, re.S) if 'UniversalForward' in p] or re.findall(r'Pass\s*\{(.*?ENDHLSL)', s, re.S)
    code = (shared[0] if shared else '') + re.search(r'HLSLPROGRAM(.*?)ENDHLSL', lit[0], re.S).group(1)
    here, seen = os.path.dirname(path), set()

    def include(m):
        name = m.group(1)
        if name.startswith('Packages/') or name in seen: return ''
        seen.add(name)
        for p in (os.path.join(here, name), os.path.join('Assets/_Friendvale/Art/Shaders', os.path.basename(name)), name):
            try: return re.sub(r'#include\s+"([^"]+)"', include, read(os.path.normpath(p), at))
            except (OSError, subprocess.CalledProcessError): pass
        raise SystemExit(f'{path}: include not found: {name}')
    code = re.sub(r'#include\s+"([^"]+)"', include, code)
    code = re.sub(r'#pragma[^\n]*', '', code)
    for condition, yes in take.items():
        code, n = re.subn(r'UNITY_BRANCH\s+if\s*\(' + re.escape(condition) + r'\)', f'if ({"true" if yes else "false"})', code)
        if n == 0 and not at: raise SystemExit(f'{path}: no branch reads "UNITY_BRANCH if ({condition})"; mend tools/mali/limits.json')
    return re.sub(r'(?<![\w.])(\d+\.?\d*)h\b', lambda m: 'half(' + (m.group(1) if '.' in m.group(1) else m.group(1) + '.0') + ')', open(os.path.join(HERE, 'urp.hlsl')).read() + code)


def translate(text, out, defines):
    for stage in ('vert', 'frag'):
        entry = stage
        open(f'{out}.{stage}.hlsl', 'w').write(text)
        p = subprocess.run(['glslangValidator', '-D', '-V', '--target-env', 'vulkan1.1', '-S', stage, '-e', entry, '--auto-map-bindings', '--auto-map-locations', '-Os'] + ['-D' + d for d in defines]
                           + ['-o', f'{out}.{stage}.spv', f'{out}.{stage}.hlsl'], capture_output=True, text=True)
        if p.returncode: raise SystemExit(f'{os.path.basename(out)}: a stand-in is missing in tools/mali/urp.hlsl, or the shader has a fault:\n' + '\n'.join(l for l in p.stdout.splitlines() if 'ERROR' in l)[:1500])
        # Numbers that are the same for a whole draw stand in a store of their own, as with Arm's compiler, instead of taking up room among a dot's own values.
        p = subprocess.run(['spirv-cross', f'{out}.{stage}.spv', '--es', '--glsl-emit-ubo-as-plain-uniforms', '--version', '320', '--entry', entry, '--stage', stage], capture_output=True, text=True)
        if p.returncode: raise SystemExit(f'{os.path.basename(out)}: {p.stderr[:800]}')
        g = p.stdout
        if stage == 'frag': g = re.sub(r'(layout\([^)]*std140\) uniform )(\w+)', r'\1F_\2', g)       # both stages number their uniforms on their own
        g = re.sub(r'layout\(binding = \d+, std140\)', 'layout(std140)', g)
        g = re.sub(r'layout\(binding = \d+\) uniform', 'uniform', g)
        open(f'{out}.{stage}.glsl', 'w').write(g)


def count(names):
    lib = f'{MALI}/out/usr/local/lib/{os.uname().machine}-linux-gnu'
    env = dict(os.environ, LD_LIBRARY_PATH=lib, LIBGL_DRIVERS_PATH=lib + '/dri', GBM_BACKENDS_PATH=lib + '/gbm', LD_PRELOAD=lib + '/libpanfrost_noop_drm_shim.so',
               PAN_GPU_ID='7212', BIFROST_MESA_DEBUG='shaderdb', PAN_MESA_DEBUG='shaderdb,precompile', MESA_GLES_VERSION_OVERRIDE='3.2', MESA_SHADER_CACHE_DISABLE='1')
    if not os.path.exists(MALI + '/pan'): raise SystemExit('No compiler yet: run tools/mali/setup.sh first')
    text = subprocess.run([MALI + '/pan'] + names, env=env, capture_output=True, text=True)
    found, now = {}, ''
    for l in (text.stderr + text.stdout).splitlines():
        if l.startswith('##'): now = l[3:].strip(); found[now] = {}
        m = re.match(r'MESA_SHADER_(\w+) shader: (\d+) instrs.*?([\d.]+) cycles, ([\d.]+) arith, ([\d.]+) t, ([\d.]+) ldst, ([\d.]+) v.*?(\d) threads', l)
        if m: found[now][m[1]] = dict(arith=float(m[4]), tex=float(m[5]), vary=float(m[7]), half=m[8] == '1')
    for n in names:
        if 'FRAGMENT' not in found.get(n, {}): raise SystemExit(f'{os.path.basename(n)} did not compile:\n' + (text.stdout + text.stderr)[-1500:])
    return found


def main():
    args = sys.argv[1:]; at = None
    if '--at' in args: i = args.index('--at'); at = args[i + 1]; del args[i:i + 2]
    rows = [r for r in json.load(open(os.path.join(HERE, 'limits.json'))) if not args or os.path.basename(r['shader']).split('.')[0] in args]
    with tempfile.TemporaryDirectory() as tmp:
        names, uncut = [], []
        for k, r in enumerate(rows):
            defines = ['_MAIN_LIGHT_SHADOWS'] + (['_SHADOWS_SOFT'] if r.get('soft') else []) + r.get('defines', [])
            names.append(f'{tmp}/{k}'); uncut.append(f'{tmp}/{k}w')
            translate(source(r['shader'], at, dict(r.get('take', {}), **(r.get('before', {}) if at else {}))), names[-1], defines)
            translate(source(r['shader'], at, {}), uncut[-1], defines)
        found = count(names + uncut)
    over = 0
    print(f'{"":44}{"cycles":>7}{"limit":>7}   arithmetic  textures  varyings  half  a corner')
    for r, n, u in zip(rows, names, uncut):
        f = found[n]['FRAGMENT']; worst = max(f['arith'], f['tex'], f['vary']); half = found[u]['FRAGMENT']['half']; bad = worst > r['limit'] + 0.005 or half and not r.get('half')
        over += bad
        corner = sum(found[n][s]['arith'] for s in found[n] if s != 'FRAGMENT')
        print(f'{r["name"]:44}{worst:7.1f}{r["limit"]:7.1f}   {f["arith"]:10.1f}{f["tex"]:10.1f}{f["vary"]:10.1f}  {"yes" if half else "no":>4}{corner:10.1f}{"   OVER THE LIMIT" if bad and not at else ""}')
    if over and not at: sys.exit(1)


if __name__ == '__main__': main()
