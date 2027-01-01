# SPDX-License-Identifier: MIT
# O compilador do Windows valida os pontos de entrada de Shader Model 5 em memoria.
$ErrorActionPreference = 'Stop'
Add-Type -TypeDefinition @'
using System;
using System.IO;
using System.Runtime.InteropServices;

public static class SomniumShaders {
    [ComImport, Guid("8BA5FB08-5195-40E2-AC58-0D989C3A0102"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ID3DBlob {
        [PreserveSig] IntPtr GetBufferPointer();
        [PreserveSig] UIntPtr GetBufferSize();
    }

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("d3dcompiler_47.dll", ExactSpelling=true, CharSet=CharSet.Ansi)]
    static extern int D3DCompile(byte[] data, UIntPtr size, string name, IntPtr defines, IntPtr include,
        string entryPoint, string profile, uint flags, uint flags2, out ID3DBlob code, out ID3DBlob diagnostics);

    public static void Compile(string path, string entry, string profile) {
        byte[] data = File.ReadAllBytes(path);
        ID3DBlob code, diagnostics;
        const uint strict = 1 << 11, warningsAsErrors = 1 << 18;
        string name = Path.GetFileName(path);
        int result = D3DCompile(data, (UIntPtr)data.Length, name, IntPtr.Zero, IntPtr.Zero,
            entry, profile, strict | warningsAsErrors, 0, out code, out diagnostics);
        try {
            if (result < 0 || code == null || code.GetBufferSize() == UIntPtr.Zero)
                throw new Exception(name + " " + entry + ": " + (diagnostics == null
                    ? result.ToString("X8") : Marshal.PtrToStringAnsi(diagnostics.GetBufferPointer())));
            Console.WriteLine("{0} {1} {2} ({3} bytes)", name, entry, profile, code.GetBufferSize());
        } finally {
            if (code != null) Marshal.ReleaseComObject(code);
            if (diagnostics != null) Marshal.ReleaseComObject(diagnostics);
        }
    }
}
'@

$files = Get-ChildItem -LiteralPath "$PSScriptRoot/../shaders" -File -Filter '*.hlsl'
if (!$files) { throw 'Nenhum arquivo .hlsl encontrado.' }
foreach ($shader in $files) {
    [SomniumShaders]::Compile($shader.FullName, 'VSMain', 'vs_5_0')
    # As particulas herdam o pixel shader de PointsMaterial.
    if ($shader.Name -ne 'Particles.hlsl') {
        [SomniumShaders]::Compile($shader.FullName, 'PSMain', 'ps_5_0')
    }
}
