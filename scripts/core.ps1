. "$PSScriptRoot/tools.ps1"
$wasi = '.deps/wasi-sdk-35.0-x86_64-windows'
if (!(Test-Path "$wasi/bin/clang.exe")) {
    Get-SomniumDependency "https://github.com/WebAssembly/wasi-sdk/releases/download/wasi-sdk-35/wasi-sdk-35.0-x86_64-windows.tar.gz" '.deps/wasi.tar.gz' '1b7b1a913800d15a033e70ec0d2ea5809023e683e08d0d57fd88c752545935ab'
    & $SomniumTar -xf .deps/wasi.tar.gz -C .deps
    Test-SomniumExit
}
$lua = '.deps/lua-5.4.8/src'
if (!(Test-Path "$lua/lua.h")) {
    Get-SomniumDependency "https://www.lua.org/ftp/lua-5.4.8.tar.gz" '.deps/lua.tar.gz' '4F18DDAE154E793E46EEAB727C59EF1C0C0C2B744E7B94219710D76F530629AE'
    & $SomniumTar -xf .deps/lua.tar.gz -C .deps
    Test-SomniumExit
}
$units = Get-ChildItem "$lua/*.c" | Where-Object { $_.BaseName -notin 'lua','luac','liolib','loadlib','loslib','ldblib','lcorolib','linit' } | ForEach-Object { $_.FullName }
$symbols = @(
    'body_buffer','body_stride','pair_buffer','contact_buffer','grid_buffer','pair_overflow','physics','route'
    'surface_buffer','surface_impact'
    'filter_buffer','filter_capacity','physics_settings_buffer','physics_settings_size'
    'angular_buffer','angular_capacity','angular_stride','angular_integrate'
    'query_buffer','query_begin','query_rotation','query_test','query_forward','query_capsule','query_box'
    'animation_keys','animation_capacity','animation_result','animation_cursor','animation_sample'
    'step_seconds','clock_advance','clock_remainder','clock_dropped','simulate'
    'motion_buffer','control','camera_look','camera_first','camera_follow','agent_plan','agent_steer'
    'lua_input','lua_message','script_new','script_load','script_tick','script_close'
) | ForEach-Object { "-Wl,--export=$_" }
foreach ($unit in 'physics','simulation','animation') {
    & "$wasi/bin/clang++.exe" -std=c++20 -O3 -fno-exceptions -c "native/$unit.cpp" -o ".deps/$unit.o"
    Test-SomniumExit
}
& "$wasi/bin/clang.exe" -O2 -std=c11 -D_WASI_EMULATED_PROCESS_CLOCKS -D_WASI_EMULATED_SIGNAL -I $lua -mllvm -wasm-enable-sjlj -mexception-handling -mexec-model=reactor '-Wl,--strip-all' '-Wl,--max-memory=134217728' '-Wl,-z,stack-size=1048576' @symbols .deps/physics.o .deps/simulation.o .deps/animation.o native/lua.c @units -lsetjmp -lwasi-emulated-process-clocks -lwasi-emulated-signal -o .deps/core.wasm
Test-SomniumExit
Copy-Item -LiteralPath .deps/core.wasm -Destination engine/core.wasm
Get-SomniumDigest engine/core.wasm
