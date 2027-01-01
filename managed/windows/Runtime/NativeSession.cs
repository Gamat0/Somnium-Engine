// SPDX-License-Identifier: MIT
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Somnium.Windows;

// Um processo de simulação por sessão. O editor nunca carrega código do projeto
// na sua própria VM. As operações são serializadas e podem ser interrompidas.
public sealed partial class NativeSession : IDisposable
{
    private int screenWidth, screenHeight;
    private readonly Process? worker;
    internal MatchRoom? Room { get; set; }
    internal bool Replica => Room?.Role == MatchRole.Guest;
    private readonly SemaphoreSlim pipe = new(1, 1);
    private readonly CancellationTokenSource shutdown = new();
    private readonly Dictionary<string, JsonObject> objects = [];
    private readonly NativeAudio audio = new();
    private readonly Dictionary<string, double> saves = [];
    private string? savePath;
    private string? preferencesPath, preferencesSnapshot;
    private bool preferencesWarning;
    private bool disposed;
    private string lastError = "";
    public JsonObject Scene { get; private set; } = [];
    public JsonObject State { get; private set; } = [];
    public int ContactCount => State["contactCount"]?.GetValue<int>() ?? 0;
    public int SensorCount => State["sensorCount"]?.GetValue<int>() ?? 0;
    // A política do cursor é local. Não a inclua nos pacotes de rede do MatchRoom.
    internal JsonObject? ScriptCursor { get; set; }
    public JsonArray Hud { get; private set; } = [];
    internal JsonArray? BodyMotion { get; private set; }
    internal bool TrackAngularVelocity { get; init; }
    internal void ResetMotion() => BodyMotion = null;
    public string Language { get; set; } = "pt-BR";
    public string? SaveDirectory { get; set; }
    public bool Muted { get => audio.Muted; set => audio.Muted = value; }
    public double Volume { get => audio.Volume; set => audio.Volume = Math.Clamp(value, 0, 1); }
    public event Action<string, bool>? Log;
    public event Action<string, bool, bool, string?, string?>? ConsoleLog;
    void EmitLog(string text, bool error, bool warning = false, string? source = null, string? stack = null)
    {
        Log?.Invoke(text, error);
        ConsoleLog?.Invoke(text, error, warning, source, stack);
    }
    public void PauseAudio(bool pause) { if (!disposed) audio.Pause(pause); }

    private NativeSession(MatchRoom room, JsonObject project)
    {
        Room = room;
        audio.Open(project);
    }

    internal static async Task<NativeSession> Mirror(MatchRoom room, JsonObject project, bool muted, CancellationToken token = default)
    {
        if (room.Role != MatchRole.Guest) throw new InvalidOperationException();
        var session = new NativeSession(room, project) { Muted = muted };
        try
        {
            await room.Initial(session, token);
            return session;
        }
        catch { session.Dispose(); throw; }
    }

    internal void ApplyReplica(JsonObject frame)
    {
        if (!Replica) throw new InvalidOperationException();
        if (frame["playerPrefs"] != null || frame["events"] is not JsonArray events || events.Count > 500 ||
            events.Any(e => e?["kind"]?.ToString() is not ("sound" or "stop")))
            throw new InvalidDataException("Evento de rede inválido.");
        Apply(frame);
    }

    public NativeSession(string? runtimeDir = null)
    {
        var root = Path.GetFullPath(runtimeDir ?? Path.Combine(AppContext.BaseDirectory, "Runtime"));
        var utf8 = new UTF8Encoding(false);
        var info = new ProcessStartInfo(Path.Combine(root, "node.exe"))
        {
            WorkingDirectory = root,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardInputEncoding = utf8,
            StandardOutputEncoding = utf8,
            StandardErrorEncoding = utf8
        };
        info.ArgumentList.Add("--permission");
        info.ArgumentList.Add("--allow-fs-read=.");
        if (File.Exists(Path.Combine(root, "Somnium.Core.node"))) info.ArgumentList.Add("--allow-addons");
        info.ArgumentList.Add("simulation.mjs");
        info.Environment.Remove("NODE_OPTIONS");
        info.Environment.Remove("NODE_PATH");
        worker = Process.Start(info) ?? throw new IOException("Não foi possível iniciar a simulação.");
        worker.ErrorDataReceived += (_, e) => { if (!string.IsNullOrWhiteSpace(e.Data)) lastError = e.Data; };
        worker.BeginErrorReadLine();
    }

    private async Task<JsonObject> CallAsync(object request, int milliseconds = 60000)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (worker == null) throw new InvalidOperationException("A simulação desta sala é executada pelo anfitrião.");
        string line = JsonSerializer.Serialize(request);
        await pipe.WaitAsync(shutdown.Token);
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(shutdown.Token);
            timeout.CancelAfter(milliseconds);
            await worker.StandardInput.WriteLineAsync(line.AsMemory(), timeout.Token);
            var reply = await worker.StandardOutput.ReadLineAsync(timeout.Token);
            if (reply == null) throw new IOException("A simulação foi interrompida. " + lastError);
            var answer = JsonNode.Parse(reply)!.AsObject();
            if (answer["error"] is JsonValue error) throw new InvalidDataException(error.ToString());
            return answer;
        }
        catch (OperationCanceledException) when (!disposed)
        {
            Dispose();
            throw new TimeoutException("A simulação não respondeu. Verifique os scripts da cena.");
        }
        finally { pipe.Release(); }
    }

    public Task<JsonObject> ValidateAsync(JsonObject project) => CallAsync(new { op = "validate", project });
    public Task<JsonObject> AuditAsync(JsonObject project) => CallAsync(new { op = "audit", project });
    public Task<JsonObject> InspectToolsAsync(JsonArray sources) =>
        CallAsync(new { op = "tools", data = sources });
    public Task<JsonObject> RunToolAsync(JsonObject project, string scene, string path, JsonObject values,
        IEnumerable<string> selection, JsonObject catalog) =>
        CallAsync(new
        {
            op = "tools",
            project,
            scene,
            command = path,
            data = project["editorTools"],
            args = new { selection, values, catalog }
        }, 20000);
    public Task<JsonObject> CompileAsync(JsonObject project) => CallAsync(new { op = "compile", project });
    public Task<JsonObject> PackWebAsync(JsonObject project) => CallAsync(new { op = "pack", project }, 120000);
    public Task<JsonObject> EditorToolAsync(string command, JsonNode data) =>
        CallAsync(new { op = "editor", command, data });

    public async Task StartAsync(JsonObject project, string? sceneId = null, string language = "pt-BR",
                                 JsonObject? scripts = null, string? logicProbe = null)
    {
        screenWidth = project["width"]?.GetValue<int>() ?? 1280;
        ScriptCursor = null;
        screenHeight = project["height"]?.GetValue<int>() ?? 720;
        string id = project["id"]?.ToString() ?? "";
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(id)));
        savePath = SaveDirectory == null ? null : Path.Combine(SaveDirectory, hash + ".json");
        saves.Clear();
        if (savePath != null && File.Exists(savePath))
        {
            try
            {
                if (new FileInfo(savePath).Length > 262144) throw new InvalidDataException();
                var data = JsonSerializer.Deserialize<Dictionary<string, double>>(File.ReadAllText(savePath));
                if (data != null)
                    foreach (var pair in data.Take(256))
                        if (pair.Key.Length <= 80) saves[pair.Key] = pair.Value;
            }
            catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException or InvalidDataException)
            {
                EmitLog("Não foi possível ler o progresso deste jogo.", true);
                savePath = null;
            }
        }
        preferencesPath = SaveDirectory == null ? null : Path.Combine(SaveDirectory, hash + ".prefs.json");
        preferencesSnapshot = null;
        preferencesWarning = false;
        if (preferencesPath != null)
        {
            try { preferencesSnapshot = ReadPreferences(preferencesPath); }
            catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException or DecoderFallbackException)
            {
                EmitLog("Não foi possível ler PlayerPrefs. O arquivo será preservado e os valores ficarão na memória.", true);
                preferencesPath = null;
            }
        }
        var result = await CallAsync(new
        {
            op = "start", project, scene = sceneId, language, scripts, saves, logicProbe,
            trackAngularVelocity = TrackAngularVelocity,
            playerPrefs = preferencesSnapshot, party = Room?.Sample(new GameInput(), false, out _)
        });
        audio.Open(project);
        Apply(result);
    }

    public async Task TickAsync(int steps, GameInput input)
    {
        // Serializa antes de consumir os toques para não perder entradas
        // recebidas pela janela enquanto a simulação processa este passo.
        string requestedLanguage = Language;
        var effective = input;
        var party = Room?.Sample(input, steps > 0, out effective);
        var reply = CallAsync(new
        {
            op = "tick",
            steps,
            language = requestedLanguage,
            party,
            held = effective.Held,
            taps = effective.Taps,
            clicks = effective.Clicks,
            pointer = effective.Pointer,
            look = effective.Look,
            pad = effective.Pad,
            rightStick = effective.RightStick,
            // Dados locais da vista. Não retransmita texto ou dispositivos de outros jogadores.
            mouseDelta = input.MouseDelta,
            cursorLock = input.CursorLock,
            scroll = input.Scroll,
            inputString = input.InputString,
            gamepads = input.Gamepads,
            touchSupported = input.TouchSupported,
            touches = input.Contacts.Select(t => new
            {
                id = t.Id, phase = t.Phase, dt = 1.0 / 60, tapCount = 1, pressure = t.Phase < 3 ? 1 : 0,
                x = t.X * screenWidth, y = t.Y * screenHeight, dx = t.DX * screenWidth, dy = t.DY * screenHeight
            }).ToArray(),
            resetAxes = input.ResetAxes
        }, 15000);
        if (steps > 0) input.Consume();
        else input.Clicks.Clear();
        var frame = await reply;
        Apply(frame, requestedLanguage);
    }

    public async Task RestartAsync() => Apply(await CallAsync(new { op = "restart" }));

    private void Apply(JsonObject frame, string? requestedLanguage = null)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        Room?.Publish(this, frame);
        if (!Replica && frame.Remove("cursor", out JsonNode? cursor))
            ScriptCursor = cursor as JsonObject;
        BodyMotion = frame["motion"] as JsonArray;
        frame.Remove("motion");
        State = frame["state"]!.AsObject();
        frame.Remove("state");
        if (requestedLanguage == null || Language == requestedLanguage) Language = State["language"]!.ToString();
        if (frame["hud"] is JsonArray hud)
        {
            Hud = hud;
            frame.Remove("hud");
        }
        if (frame["scene"] is JsonObject scene)
        {
            Scene = scene;
            frame.Remove("scene");
            objects.Clear();
            foreach (var obj in scene["entities"]!.AsArray())
                objects.Add(obj!["id"]!.ToString(), obj.AsObject());
        }
        var entities = Scene["entities"]!.AsArray();
        foreach (var key in frame["removed"]!.AsArray())
            if (objects.Remove(key!.ToString(), out var obj)) entities.Remove(obj);
        foreach (var item in frame["added"]!.AsArray())
        {
            var added = item!.DeepClone().AsObject();
            objects.Add(added["id"]!.ToString(), added);
            entities.Add(added);
        }
        if (frame["physics"] is JsonArray updates)
            foreach (var item in updates.OfType<JsonArray>())
            {
                if (item.Count != 7 || !objects.TryGetValue(item[0]!.ToString(), out var owner) ||
                    owner["collider"] is not JsonObject body) continue;
                void Copy(string key, int i)
                {
                    if (item[i] is JsonNode value) body[key] = value.DeepClone();
                    else body.Remove(key);
                }
                Copy("type", 1);
                Copy("sensor", 2);
                Copy("friction", 3);
                Copy("staticFriction", 4);
                Copy("frictionCombine", 5);
                Copy("joint", 6);
            }
        foreach (var row in frame["changes"]!.AsArray())
        {
            var values = row!.AsArray();
            var entity = objects[values[0]!.ToString()];
            JsonNode? Take(int index)
            {
                var value = values[index];
                values[index] = null;
                return value;
            }
            for (int k = 0; k < 3; k++)
            {
                entity["position"]![k] = Take(k + 1);
                entity["rotation"]![k] = Take(k + 4);
                entity["scale"]![k] = Take(k + 7);
            }
            entity["active"] = Take(10);
            if (values.Count > 19 && values[19] != null) entity["modelMotion"] = Take(19);
            if (entity["mesh"] is JsonObject mesh)
            {
                mesh["opacity"] = Take(11);
                mesh["color"] = Take(15);
                if (values.Count > 18 && values[18] != null) mesh["spriteFlip"] = Take(18);
                if (values.Count > 20 && values[20] is JsonObject surface)
                    foreach (var (field, value) in surface)
                        if (field is "metalness" or "roughness" or "normalScale" or "occlusionStrength" or
                            "emission" or "emissionIntensity" or "alphaCut" or "tile" or "tileY" or "offsetUV" or
                            "enabled" or "forceRenderingOff" or "cast" or "receive" or "shadowMode")
                        {
                            if (value == null) mesh.Remove(field);
                            else mesh[field] = value.DeepClone();
                        }
            }
            if (entity["light"] is JsonObject light) light["power"] = Take(12);
            entity["name"] = Take(13);
            entity["tag"] = Take(14);
            if (entity["ui"] is JsonObject ui) ui["text"] = Take(16);
            if (entity["camera"] is JsonObject camera) camera["projection"] = Take(17);
        }
        if (frame["playerPrefs"] is JsonValue prefs) WritePreferences(prefs.GetValue<string>());
        bool changed = false;
        foreach (var entry in frame["events"]!.AsArray())
        {
            var item = entry!.AsObject();
            switch (item["kind"]!.ToString())
            {
                case "log":
                    EmitLog(item["text"]!.ToString(), item["error"]?.GetValue<bool>() ?? false,
                        item["warning"]?.GetValue<bool>() ?? false, item["source"]?.ToString(), item["stack"]?.ToString());
                    break;
                case "save": saves[item["key"]!.ToString()] = item["value"]!.GetValue<double>(); changed = true; break;
                case "stop": audio.Stop(item["id"]?.ToString(), item["loopsOnly"]?.GetValue<bool>() ?? false); break;
                case "sound":
                    try { audio.Play(item, State["listener"]!.AsArray()); }
                    catch (Exception e) { EmitLog("Falha de áudio · " + e.Message, true, source: "Áudio", stack: e.StackTrace); }
                    break;
            }
        }
        audio.Update(objects, State["listener"]!.AsArray());
        if (changed && savePath != null)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(savePath)!);
                var temp = savePath + "." + Environment.ProcessId + ".tmp";
                File.WriteAllText(temp, JsonSerializer.Serialize(saves));
                File.Move(temp, savePath, true);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                EmitLog("Não foi possível salvar o progresso. " + e.Message, true, source: "Progresso", stack: e.StackTrace);
            }
        }
    }

    private const int PreferencesLimit = 256 * 1024;

    private static string? ReadPreferences(string path)
    {
        if (!File.Exists(path)) return null;
        using var file = File.OpenRead(path);
        if (file.Length > PreferencesLimit) throw new InvalidDataException();
        var bytes = new byte[(int)file.Length];
        file.ReadExactly(bytes);
        return new UTF8Encoding(false, true).GetString(bytes);
    }

    // O processo de simulação não recebe acesso ao diretório do usuário.
    // Seu único retorno é o conteúdo de PlayerPrefs, nunca um caminho.
    private void WritePreferences(string data)
    {
        string? path = preferencesPath;
        if (path == null || data == preferencesSnapshot) return;
        try
        {
            if (Encoding.UTF8.GetByteCount(data) > PreferencesLimit) throw new InvalidDataException();
            if (ReadPreferences(path) != preferencesSnapshot)
            {
                if (!preferencesWarning) EmitLog("PlayerPrefs mudou em outra sessão. O arquivo gravado foi preservado.", true);
                preferencesWarning = true;
                return;
            }
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            bool created = false;
            try
            {
                using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    created = true;
                    stream.Write(Encoding.UTF8.GetBytes(data));
                }
                File.Move(temporary, path, preferencesSnapshot != null);
                created = false;
            }
            finally
            {
                if (created) File.Delete(temporary);
            }
            preferencesSnapshot = data;
            preferencesWarning = false;
        }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException or DecoderFallbackException)
        {
            if (!preferencesWarning) EmitLog("Não foi possível gravar PlayerPrefs. Os valores continuam na memória.", true);
            preferencesWarning = true;
        }
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        shutdown.Cancel();
        Room?.Dispose();
        audio.Dispose();
        if (worker == null) return;
        try
        {
            if (!worker.HasExited) worker.Kill();
        }
        catch (InvalidOperationException) { }
        finally { worker.Dispose(); }
    }
}
