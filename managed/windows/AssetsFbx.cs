// SPDX-License-Identifier: MIT
using System.Runtime.InteropServices;
using System.Text;
namespace Somnium.Windows;

internal static class FbxConverter
{
    const string Module = "Somnium.Fbx.dll";

    [DllImport(Module, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory | DllImportSearchPath.System32)]
    static extern int sn_fbx_convert([In] byte[] source, uint size, out IntPtr output, [Out] byte[] error, uint capacity);

    [DllImport(Module, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory | DllImportSearchPath.System32)]
    static extern void sn_fbx_free(IntPtr output);

    public static byte[] Convert(byte[] source)
    {
        if (source.Length is < 16 or > AssetPayload.FileLimit)
            throw new InvalidDataException("Escolha um FBX de até 32 MiB.");
        IntPtr memory = IntPtr.Zero;
        try
        {
            var error = new byte[1024];
            int length = sn_fbx_convert(source, (uint)source.Length, out memory, error, (uint)error.Length);
            if (length is < 28 or > AssetPayload.FileLimit || memory == IntPtr.Zero)
                throw new InvalidDataException(Encoding.UTF8.GetString(error).TrimEnd('\0'));
            var bytes = new byte[length];
            Marshal.Copy(memory, bytes, 0, length);
            return bytes;
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException or BadImageFormatException)
        {
            throw new InvalidDataException("Verifique Somnium.Fbx.dll na pasta do editor para Windows x64.", ex);
        }
        finally { if (memory != IntPtr.Zero) sn_fbx_free(memory); }
    }
}
