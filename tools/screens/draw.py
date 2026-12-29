"""Draws Friendvale's screens to pictures without Unity, with the game's own code.
python3 -I draw.py <work folder> [names...]    needs dotnet 8, and raw pictures made by tools/menu/raws.py in <work folder>/raw"""
import os, re, subprocess, sys
repo = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
work = os.path.abspath(sys.argv[1]); build = work + '/scr'
os.makedirs(build, exist_ok=True); os.makedirs(work + '/pics', exist_ok=True)
text = open(repo + '/tools/screens/Screens.csproj.txt').read().replace('REPO', repo)
text = re.sub(r'<Compile Include="([^"{]*)\{([^}]*)\}([^"]*)"/>', lambda m: ''.join(f'<Compile Include="{m[1]}{n}{m[3]}"/>' for n in m[2].split(',')), text)
open(build + '/Screens.csproj', 'w').write(text)
subprocess.run(['dotnet', 'build', '-c', 'Release', '-o', 'out', '-v', 'q'], cwd=build, check=True)
subprocess.run(['dotnet', build + '/out/Screens.dll', repo, work + '/raw', work + '/pics'] + sys.argv[2:], check=True)
