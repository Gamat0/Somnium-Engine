// SPDX-License-Identifier: MIT
// O Player não recebe nenhuma operação de arquivos do editor.
#include <windows.h>
#include <wincrypt.h>
#include <dwmapi.h>
#include <shlobj.h>
#include <shellapi.h>
#include <shlwapi.h>
#include <WebView2.h>
#include <filesystem>
#include <fstream>
#include <string>
#include <vector>
#include <unordered_map>
#include <atomic>
#include <functional>
#include <stdexcept>
#include <algorithm>
#include <cwctype>

namespace fs = std::filesystem;
using std::runtime_error;
using std::string;
using std::wstring;
static HWND window;
static ICoreWebView2Controller *controller = nullptr;
static ICoreWebView2 *web = nullptr;
static fs::path appDir, dataDir, profile, entry;
static wstring address;
static bool changed = false;
static constexpr auto title =
#ifdef SOMNIUM_EDITOR
    L"Somnium";
#else
    L"Somnium Player";
#endif

static wstring take(LPWSTR value) {
    wstring v = value ? value : L"";
    CoTaskMemFree(value);
    return v;
}
static wstring wide(const string &text) {
    if (text.empty())
        return {};
    int n = MultiByteToWideChar(CP_UTF8, MB_ERR_INVALID_CHARS, text.data(), int(text.size()), nullptr, 0);
    if (!n)
        throw runtime_error("Texto UTF-8 inválido.");
    wstring result(n, 0);
    MultiByteToWideChar(CP_UTF8, MB_ERR_INVALID_CHARS, text.data(), int(text.size()), result.data(), n);
    return result;
}
static string utf8(const wstring &text) {
    if (text.empty())
        return {};
    int n = WideCharToMultiByte(CP_UTF8, WC_ERR_INVALID_CHARS, text.data(), int(text.size()), nullptr, 0,
                                nullptr, nullptr);
    if (!n)
        throw runtime_error("Texto Unicode inválido.");
    string result(n, 0);
    WideCharToMultiByte(CP_UTF8, WC_ERR_INVALID_CHARS, text.data(), int(text.size()), result.data(), n,
                        nullptr, nullptr);
    return result;
}
static fs::path folder(REFKNOWNFOLDERID id) {
    PWSTR p = nullptr;
    if (FAILED(SHGetKnownFolderPath(id, KF_FLAG_CREATE, nullptr, &p)))
        throw runtime_error("Pasta do usuário indisponível.");
    return fs::path(take(p));
}
static void fail(const wchar_t *msg) {
    MessageBoxW(window, msg, title, MB_ICONERROR);
    PostQuitMessage(1);
}
template <class Interface, class First, class Second> class Handler final : public Interface {
    using Callback = std::function<HRESULT(First, Second)>;
    Callback cb;
    std::atomic<ULONG> count{1};
    GUID iid{};

  public:
    explicit Handler(Callback f, const wchar_t *guid) : cb(f) { IIDFromString(guid, &iid); }
    HRESULT STDMETHODCALLTYPE QueryInterface(REFIID id, void **dest) override {
        if (!dest)
            return E_POINTER;
        if (id == IID_IUnknown || id == iid) {
            *dest = static_cast<Interface *>(this);
            AddRef();
            return S_OK;
        }
        *dest = nullptr;
        return E_NOINTERFACE;
    }
    ULONG STDMETHODCALLTYPE AddRef() override { return ++count; }
    ULONG STDMETHODCALLTYPE Release() override {
        auto n = --count;
        if (!n)
            delete this;
        return n;
    }
    HRESULT STDMETHODCALLTYPE Invoke(First a, Second b) override { return cb(a, b); }
};

#ifdef SOMNIUM_EDITOR
namespace store {
constexpr size_t limit = 96 * 1024 * 1024;
fs::path projects, backups, exports;
std::unordered_map<wstring, fs::file_time_type> revisions;
std::unordered_map<wstring, fs::path> delivered;
static bool valid(const wstring &s) {
    return !s.empty() && s.size() <= 80 &&
           s.find_first_not_of(L"0123456789abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ-_") ==
               wstring::npos;
}
// O nome de um script acompanha a classe. Aceite letras acentuadas sem
// permitir caminhos, extensões extras ou nomes reservados de dispositivos.
static bool scriptName(const wstring &s) {
    if (s.empty() || s.size() > 80)
        return false;
    wstring upper = s;
    CharUpperBuffW(upper.data(), static_cast<DWORD>(upper.size()));
    if (upper == L"CON" || upper == L"PRN" || upper == L"AUX" || upper == L"NUL" ||
        (upper.size() == 4 && (upper.starts_with(L"COM") || upper.starts_with(L"LPT")) &&
         wstring(L"0123456789¹²³").find(upper[3]) != wstring::npos))
        return false;
    for (wchar_t c : s)
        if (c != L'_' && !IsCharAlphaNumericW(c))
            return false;
    return true;
}
static wstring stamp() {
    SYSTEMTIME t{};
    GetLocalTime(&t);
    wchar_t b[64]{};
    swprintf(b, 64, L"%04u%02u%02u-%02u%02u%02u-%03u", t.wYear, t.wMonth, t.wDay, t.wHour, t.wMinute,
             t.wSecond, t.wMilliseconds);
    return b;
}
static string read(const fs::path &p) {
    if (fs::is_symlink(p) || !fs::is_regular_file(p))
        throw runtime_error("Arquivo ausente.");
    const auto size = fs::file_size(p);
    if (size > limit)
        throw runtime_error("Projeto maior que 96 MiB.");
    string bytes(size, 0);
    if (!std::ifstream(p, std::ios::binary).read(bytes.data(), size))
        throw runtime_error("Falha de leitura.");
    return bytes;
}
static void write(const fs::path &p, const string &bytes) {
    if (bytes.empty() || bytes.size() > limit)
        throw runtime_error("Arquivo vazio ou maior que 96 MiB.");
    std::ofstream out(p, std::ios::binary | std::ios::trunc);
    out.write(bytes.data(), bytes.size());
    out.close();
    if (!out || read(p) != bytes)
        throw runtime_error("Falha ao verificar gravação. Confira o espaço em disco.");
}
// O editor envia o pacote da IDE como base64. Somente o editor possui essa ponte.
static string decodeZip(const wstring &text) {
    DWORD n = 0;
    const auto bad = []() { return runtime_error("Arquivo ZIP inválido ou maior que 96 MiB."); };
    if (text.empty() || text.size() > 2 * limit ||
        !CryptStringToBinaryW(text.data(), DWORD(text.size()), CRYPT_STRING_BASE64, nullptr, &n, nullptr,
                              nullptr) ||
        n < 4 || n > limit)
        throw bad();
    string data(n, 0);
    if (!CryptStringToBinaryW(text.data(), DWORD(text.size()), CRYPT_STRING_BASE64,
                              reinterpret_cast<BYTE *>(data.data()), &n, nullptr, nullptr) ||
        data.size() != n || !data.starts_with("PK\003\004"))
        throw bad();
    return data;
}
static wstring run(const wstring &cmd, const wstring &id, const wstring &body) {
    if (cmd == L"dirty") {
        changed = body == L"1";
        return {};
    }
    if (cmd == L"root")
        return projects.wstring();
    if (cmd == L"list") {
        wstring all;
        for (auto &f : fs::directory_iterator(projects)) {
            if (f.is_regular_file() && !f.is_symlink() && f.path().extension() == L".somnium" &&
                valid(f.path().stem().wstring()))
                all += f.path().stem().wstring() + L"\n";
        }
        return all;
    }
    if (cmd == L"show") {
        const auto p = delivered.contains(id) ? delivered[id] : id == L"backups" ? backups : projects;
        if ((INT_PTR)ShellExecuteW(window, L"open", p.c_str(), nullptr, nullptr, SW_SHOWNORMAL) <= 32)
            throw runtime_error("Não foi possível abrir a pasta.");
        return p.wstring();
    }
    if (cmd == L"cs") {
        if (!scriptName(id))
            throw runtime_error("O Windows não aceita esse nome de arquivo C#.");
    } else if (!valid(id))
        throw runtime_error("Identificador inválido.");
    auto path = projects / (id + L".somnium");
    if (cmd == L"read") {
        auto t = fs::last_write_time(path);
        auto data = wide(read(path));
        revisions[id] = t;
        return data;
    }
    if (cmd == L"save") {
        const bool exists = fs::exists(path);
        auto check = [&]() {
            if (exists != revisions.contains(id) || fs::exists(path) != exists ||
                (exists && revisions[id] != fs::last_write_time(path)))
                throw runtime_error("O projeto mudou fora do editor. Exporte uma cópia antes de reabrir.");
        };
        check();
        auto temp = projects / (id + L"." + stamp() + L".tmp");
        if (fs::exists(temp))
            throw runtime_error("Conflito no arquivo temporário.");
        write(temp, utf8(body));
        if (exists) {
            auto old = backups / (id + L"." + stamp() + L".somnium");
            fs::copy_file(path, old);
            if (read(old) != read(path))
                throw runtime_error("Cópia de segurança inválida.");
        }
        check();
        if (!MoveFileExW(temp.c_str(), path.c_str(),
                         MOVEFILE_WRITE_THROUGH | (exists ? MOVEFILE_REPLACE_EXISTING : 0)))
            throw runtime_error("Falha ao substituir o projeto. A versão anterior foi preservada.");
        revisions[id] = fs::last_write_time(path);
        return path.wstring();
    }
    if (cmd == L"windows" || cmd == L"html" || cmd == L"copy" || cmd == L"lua" || cmd == L"cs" ||
        cmd == L"ide") {
        const auto dest = exports / (id + L"-" + stamp());
        if (!fs::create_directory(dest))
            throw runtime_error("Falha ao criar a pasta de saída.");
        if (cmd == L"copy")
            write(dest / (id + L".somnium"), utf8(body));
        else if (cmd == L"lua")
            write(dest / (id + L".lua"), utf8(body));
        else if (cmd == L"cs")
            write(dest / (id + L".cs"), utf8(body));
        else if (cmd == L"ide")
            write(dest / (id + L".zip"), decodeZip(body));
        else {
            write(dest / L"index.html", utf8(body));
            if (cmd == L"windows") {
                fs::copy_file(appDir / L"Player.exe", dest / L"Jogar.exe");
                fs::copy_file(appDir / L"WebView2Loader.dll", dest / L"WebView2Loader.dll");
                fs::copy_file(appDir / L"Player-Licencas.txt", dest / L"Licencas.txt");
            }
        }
        delivered[id] = dest;
        return dest.wstring();
    }
    throw runtime_error("Ação indisponível.");
}
static HRESULT receive(ICoreWebView2 *sender, ICoreWebView2WebMessageReceivedEventArgs *args) {
    LPWSTR url = nullptr, message = nullptr;
    if (FAILED(args->get_Source(&url)) || take(url) != address ||
        FAILED(args->TryGetWebMessageAsString(&message)))
        return S_OK;
    const auto raw = take(message);
    auto a = raw.find(L'\n'), b = raw.find(L'\n', a + 1), c = raw.find(L'\n', b + 1);
    if (a > 12 || b == wstring::npos || c == wstring::npos)
        return S_OK;
    const auto ticket = raw.substr(0, a);
    wstring reply;
    try {
        auto output = run(raw.substr(a + 1, b - a - 1), raw.substr(b + 1, c - b - 1), raw.substr(c + 1));
        if (output.size() > limit)
            throw runtime_error("Resposta grande demais.");
        reply = ticket + L"\nok\n" + output;
    } catch (const fs::filesystem_error &) {
        reply = ticket + L"\nerror\nFalha no sistema de arquivos. Confira a pasta e as permissões.";
    } catch (const std::exception &ex) {
        reply = ticket + L"\nerror\n" + wide(ex.what());
    }
    sender->PostWebMessageAsString(reply.c_str());
    return S_OK;
}
} // namespace store
#endif

static void resize() {
    if (controller) {
        RECT area{};
        GetClientRect(window, &area);
        controller->put_Bounds(area);
    }
}
static HRESULT initialize(HRESULT result, ICoreWebView2Controller *ctrl) {
    if (FAILED(result) || !ctrl) {
        fail(L"Não foi possível iniciar a janela do WebView2.");
        return S_OK;
    }
    controller = ctrl;
    ctrl->AddRef();
    ctrl->get_CoreWebView2(&web);
    IID colorApi{};
    IIDFromString(L"{C979903E-D4CA-4228-92EB-47EE3FA96EAB}", &colorApi);
    ICoreWebView2Controller2 *view = nullptr;
    if (SUCCEEDED(ctrl->QueryInterface(colorApi, reinterpret_cast<void **>(&view)))) {
        view->put_DefaultBackgroundColor({255, 12, 17, 26});
        view->Release();
    }
    if (!web) {
        fail(L"WebView2 indisponível.");
        return S_OK;
    }
    ICoreWebView2Settings *settings = nullptr;
    if (SUCCEEDED(web->get_Settings(&settings))) {
        settings->put_IsStatusBarEnabled(FALSE);
        settings->put_AreDefaultContextMenusEnabled(FALSE);
        settings->put_IsZoomControlEnabled(FALSE);
        settings->put_AreDevToolsEnabled(FALSE);
#ifdef SOMNIUM_EDITOR
        settings->put_IsWebMessageEnabled(TRUE);
#else
        settings->put_IsWebMessageEnabled(FALSE);
#endif
        settings->Release();
    }
    EventRegistrationToken token{};
#ifdef SOMNIUM_EDITOR
    using Messages = Handler<ICoreWebView2WebMessageReceivedEventHandler, ICoreWebView2 *,
                             ICoreWebView2WebMessageReceivedEventArgs *>;
    auto handler = new Messages(store::receive, L"{57213F19-00E6-49FA-8E07-898EA01ECBD2}");
    web->add_WebMessageReceived(handler, &token);
    handler->Release();
#endif
    using Navigation = Handler<ICoreWebView2NavigationStartingEventHandler, ICoreWebView2 *,
                               ICoreWebView2NavigationStartingEventArgs *>;
    auto nav = new Navigation(
        [](ICoreWebView2 *, ICoreWebView2NavigationStartingEventArgs *a) {
            LPWSTR uri = nullptr;
            if (FAILED(a->get_Uri(&uri)) || take(uri) != address || changed)
                a->put_Cancel(TRUE);
            return S_OK;
        },
        L"{9ADBE429-F36D-432B-9DDC-F8881FBD76E3}");
    web->add_NavigationStarting(nav, &token);
    nav->Release();
    using Popup = Handler<ICoreWebView2NewWindowRequestedEventHandler, ICoreWebView2 *,
                          ICoreWebView2NewWindowRequestedEventArgs *>;
    auto pop = new Popup(
        [](ICoreWebView2 *, ICoreWebView2NewWindowRequestedEventArgs *e) {
            e->put_Handled(TRUE);
            return S_OK;
        },
        L"{D4C185FE-C81C-4989-97AF-2D3FA7AB5651}");
    web->add_NewWindowRequested(pop, &token);
    pop->Release();
    resize();
    web->Navigate(address.c_str());
    ctrl->put_IsVisible(TRUE);
    ctrl->MoveFocus(COREWEBVIEW2_MOVE_FOCUS_REASON_PROGRAMMATIC);
    return S_OK;
}
static HRESULT environment(HRESULT result, ICoreWebView2Environment *env) {
    if (FAILED(result) || !env) {
        fail(L"É necessário o Microsoft Edge WebView2 Runtime.");
        return S_OK;
    }
    using Ready = Handler<ICoreWebView2CreateCoreWebView2ControllerCompletedHandler, HRESULT,
                          ICoreWebView2Controller *>;
    auto handler = new Ready(initialize, L"{6C4819F3-C9B7-4260-8127-C9F5BDE7F68C}");
    auto hr = env->CreateCoreWebView2Controller(window, handler);
    handler->Release();
    if (FAILED(hr))
        fail(L"Não foi possível criar o controlador WebView2.");
    return S_OK;
}
static LRESULT CALLBACK process(HWND h, UINT msg, WPARAM w, LPARAM l) {
    switch (msg) {
    case WM_SIZE:
        resize();
        return 0;
    case WM_GETMINMAXINFO: {
        auto info = (MINMAXINFO *)l;
#ifdef SOMNIUM_EDITOR
        info->ptMinTrackSize = POINT{1000, 650};
#else
        info->ptMinTrackSize = POINT{400, 260};
#endif
        return 0;
    }
    case WM_DPICHANGED: {
        auto r = (RECT *)l;
        SetWindowPos(h, nullptr, r->left, r->top, r->right - r->left, r->bottom - r->top,
                     SWP_NOZORDER | SWP_NOACTIVATE);
        return 0;
    }
    case WM_SETFOCUS:
        if (controller)
            controller->MoveFocus(COREWEBVIEW2_MOVE_FOCUS_REASON_PROGRAMMATIC);
        return 0;
    case WM_CLOSE:
        if (changed && MessageBoxW(h, L"Há mudanças sem salvar. Deseja fechar e descartá-las?", title,
                                   MB_ICONWARNING | MB_YESNO | MB_DEFBUTTON2) != IDYES)
            return 0;
        DestroyWindow(h);
        return 0;
    case WM_DESTROY:
        PostQuitMessage(0);
        return 0;
    }
    return DefWindowProcW(h, msg, w, l);
}

int WINAPI wWinMain(HINSTANCE instance, HINSTANCE, LPWSTR, int show) {
    try {
        SetProcessDpiAwarenessContext(DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2);
        if (FAILED(CoInitializeEx(nullptr, COINIT_APARTMENTTHREADED)))
            return 1;
        wchar_t filename[32768]{};
        GetModuleFileNameW(nullptr, filename, 32768);
        appDir = fs::path(filename).parent_path();
        entry = appDir / L"index.html";
        if (!fs::exists(entry))
            throw runtime_error("Mantenha index.html ao lado do executável.");
        profile = folder(FOLDERID_LocalAppData) / L"Somnium" / title;
        dataDir = folder(FOLDERID_Documents) / L"Somnium";
        wchar_t temp[32768]{};
        auto length = GetEnvironmentVariableW(L"SOMNIUM_TEST_ROOT", temp, 32768);
        if (length && length < 32768) {
            dataDir = fs::path(temp);
            profile = dataDir / L"TestProfile" / title;
        }
#ifdef SOMNIUM_EDITOR
        fs::create_directories(store::projects = dataDir / L"Projetos");
        fs::create_directories(store::backups = dataDir / L"Backups");
        fs::create_directories(store::exports = dataDir / L"Exportados");
#endif
        fs::create_directories(profile);
        DWORD len = 32768;
        if (FAILED(UrlCreateFromPathW(entry.c_str(), filename, &len, 0)))
            throw runtime_error("Caminho inválido.");
        address = filename;
        HMODULE lib = LoadLibraryExW((appDir / L"WebView2Loader.dll").c_str(), nullptr,
                                     LOAD_LIBRARY_SEARCH_DLL_LOAD_DIR | LOAD_LIBRARY_SEARCH_SYSTEM32);
        if (!lib)
            throw runtime_error("Mantenha WebView2Loader.dll ao lado do executável.");
        auto create = reinterpret_cast<decltype(&CreateCoreWebView2EnvironmentWithOptions)>(
            GetProcAddress(lib, "CreateCoreWebView2EnvironmentWithOptions"));
        if (!create)
            throw runtime_error("Falha ao inicializar WebView2.");
        WNDCLASSW cls{};
        cls.hInstance = instance;
        cls.lpszClassName = L"SomniumWindow";
        cls.hCursor = LoadCursorW(nullptr, IDC_ARROW);
        cls.hbrBackground = CreateSolidBrush(RGB(12, 17, 26));
        cls.lpfnWndProc = process;
        cls.hIcon = LoadIconW(instance, MAKEINTRESOURCEW(1));
        RegisterClassW(&cls);
        window = CreateWindowExW(0, cls.lpszClassName, title, WS_OVERLAPPEDWINDOW, CW_USEDEFAULT,
                                 CW_USEDEFAULT, 1360, 840, nullptr, nullptr, instance, nullptr);
        if (!window)
            throw runtime_error("Não foi possível abrir a janela.");
        BOOL dark = TRUE;
        COLORREF caption = RGB(16, 26, 40);
        DwmSetWindowAttribute(window, DWMWA_USE_IMMERSIVE_DARK_MODE, &dark, sizeof(dark));
        DwmSetWindowAttribute(window, DWMWA_CAPTION_COLOR, &caption, sizeof(caption));
        if (show != SW_HIDE)
            ShowWindow(window, show == SW_SHOWNORMAL ? SW_SHOWMAXIMIZED : show);
        using Ready = Handler<ICoreWebView2CreateCoreWebView2EnvironmentCompletedHandler, HRESULT,
                              ICoreWebView2Environment *>;
        auto handler = new Ready(environment, L"{4E8A3389-C9D8-4BD2-B6B5-124FEE6CC14D}");
        auto hr = create(nullptr, profile.c_str(), nullptr, handler);
        handler->Release();
        if (FAILED(hr))
            throw runtime_error("É necessário o Microsoft Edge WebView2 Runtime.");
        MSG msg{};
        while (GetMessageW(&msg, nullptr, 0, 0) > 0) {
            TranslateMessage(&msg);
            DispatchMessageW(&msg);
        }
        if (controller)
            controller->Close();
        if (web)
            web->Release();
        if (controller)
            controller->Release();
        CoUninitialize();
        return int(msg.wParam);
    } catch (const std::exception &e) {
        fail(wide(e.what()).c_str());
        return 1;
    }
}
