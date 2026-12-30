# What a pixel costs on the test phone's chip, without the phone

`CHIP=<folder> python3 tools/speed/pixel.py main .` compiles the shaders with the open Mesa compiler for the Mali-G52 and prints one pixel's work in cycles
of one core (sums, texture reads, inputs) and how many threads run at once: 2 is all of them, 1 is half, because the shader keeps more than 32 registers.
`.` is the working copy; any commit works. The compiler is not Arm's own, so compare versions with each other and don't read the numbers as milliseconds.

`<folder>` holds `libvulkan_panfrost.so`, `libpanfrost_noop_drm_shim.so` and `stat`. A built set: Mahfuz's project files, `friendvale-speed/chip`. To build it again
(Ubuntu 24.04, about ten minutes): the source of Ubuntu's `mesa` 25.2.8, in `src/panfrost/vulkan/panvk_vX_shader.c` add `.mediump_16bit_alu = true,
.mediump_16bit_derivatives = true,` to `panvk_get_spirv_options` (or every `half` counts as `float`), then `meson setup b -Dvulkan-drivers=panfrost -Dgallium-drivers=
-Dplatforms= -Dglx=disabled -Degl=disabled -Dgbm=disabled -Dopengl=false -Dgles1=disabled -Dgles2=disabled -Dtools=drm-shim -Dllvm=enabled -Dbuildtype=release`,
`ninja -C b`, and `gcc -O1 -o stat tools/speed/stat.c -lvulkan`. Needs at run time: glslang-tools, spirv-tools, libvulkan1, libllvm18.
