// SPDX-License-Identifier: MIT
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using System.Threading;

namespace Somnium.Windows;

// Um registro por janela. A criação atômica do objeto nomeado resolve duas
// aberturas simultâneas, inclusive antes de a primeira janela ficar visível.
internal sealed class WindowInstance : IDisposable
{
    static readonly NamedWaitHandleOptions scope = new() { CurrentSessionOnly = true, CurrentUserOnly = true };
    static readonly string user = CurrentUser();
    readonly Mutex registration;
    readonly Form owner;
    readonly string name;
    nint window;
    bool disposed;

    static string CurrentUser()
    {
        using var identity = WindowsIdentity.GetCurrent();
        return identity.User!.Value;
    }
    static string Name(string key) =>
        "Somnium.Window." + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(user + "/" + key)));

    public static WindowInstance? TryAcquire(string key, Form owner)
    {
        ObjectDisposedException.ThrowIf(owner.IsDisposed, owner);
        string name = Name(key);
        // O tempo de vida do identificador é o registro. Nunca esperamos na
        // thread da interface nem mantemos propriedade do mutex nessa thread.
        var registration = new Mutex(false, name, scope, out bool created);
        if (!created)
        {
            registration.Dispose();
            FocusWindow(name);
            return null;
        }
        try { return new WindowInstance(registration, name, owner); }
        catch { registration.Dispose(); throw; }
    }

    public static bool IsOpen(string key)
    {
        if (!Mutex.TryOpenExisting(Name(key), scope, out var registration)) return false;
        registration.Dispose();
        return true;
    }

    public static bool Activate(string key)
    {
        if (!IsOpen(key)) return false;
        FocusWindow(Name(key));
        return true;
    }

    WindowInstance(Mutex registration, string name, Form owner)
    {
        this.registration = registration;
        this.name = name;
        this.owner = owner;
        if (owner.IsHandleCreated) Attach(owner, EventArgs.Empty);
        owner.HandleCreated += Attach;
        owner.HandleDestroyed += Detach;
        owner.Disposed += Closed;
    }

    void Attach(object? sender, EventArgs args)
    {
        window = owner.Handle;
        if (!SetProp(window, name, 1)) throw new Win32Exception(Marshal.GetLastWin32Error());
    }

    void Detach(object? sender, EventArgs args)
    {
        if (window != 0) RemoveProp(window, name);
        window = 0;
    }

    void Closed(object? sender, EventArgs args) => Dispose();

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        owner.HandleCreated -= Attach;
        owner.HandleDestroyed -= Detach;
        owner.Disposed -= Closed;
        Detach(owner, EventArgs.Empty);
        registration.Dispose();
    }

    // O processo que recebeu o clique pede o foco. Não lemos títulos de
    // janelas nem enviamos mensagens síncronas a outro processo.
    internal static nint HandleFor(string key) => FindWindow(Name(key));
    static nint FindWindow(string name)
    {
        nint result = 0;
        EnumWindows((handle, _) =>
        {
            if (GetProp(handle, name) == 0) return true;
            result = handle;
            return false;
        }, 0);
        return result;
    }
    static void FocusWindow(string name)
    {
        nint handle = FindWindow(name);
        if (handle == 0) return;
        const int Restore = 9;
        if (IsIconic(handle)) ShowWindowAsync(handle, Restore);
        nint popup = GetLastActivePopup(handle);
        if (popup != 0 && popup != handle && IsWindowVisible(popup))
        {
            handle = popup;
            if (IsIconic(handle)) ShowWindowAsync(handle, Restore);
        }
        SetForegroundWindow(handle);
    }

    delegate bool EnumProc(nint hwnd, nint data);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool SetProp(nint hwnd, string name, nint value);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern nint GetProp(nint hwnd, string name);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern nint RemoveProp(nint hwnd, string name);
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc callback, nint data);
    [DllImport("user32.dll")] static extern bool IsIconic(nint hwnd);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(nint hwnd);
    [DllImport("user32.dll")] static extern bool ShowWindowAsync(nint hwnd, int command);
    [DllImport("user32.dll")] static extern nint GetLastActivePopup(nint hwnd);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(nint hwnd);
}
