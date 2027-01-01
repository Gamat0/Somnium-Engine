// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

// A sequência é um documento de autoria da cena. O único produto usado pelo
// jogo são animators comuns, gerados ao aplicar. A cena original nunca recebe
// poses de prévia e continua disponível durante toda a edição.
internal sealed class DirectorSession
{
    public const string CameraRow = "$camera";
    public JsonObject Source { get; }
    readonly Dictionary<string, JsonObject> entities;
    readonly Dictionary<string, JsonObject?> originals;
    readonly HashSet<string> managed = [];
    readonly HashSet<string> previousTargets = [];
    readonly Dictionary<string, JsonObject> compiled = [];
    readonly string baseCamera;
    readonly DirectorSequence opened;
    readonly List<Snapshot> undo = [], redo = [];
    readonly List<string> recovery = [];
    readonly record struct Snapshot(DirectorSequence Data, string Lane, string Item, double Time);
    string editToken = "";
    DirectorBlock? copiedBlock;
    DirectorShot? copiedShot;
    public DirectorSequence Data { get; private set; }
    public bool Modified => !ReferenceEquals(opened, Data);
    public bool CanUndo => undo.Count != 0;
    public bool CanRedo => redo.Count != 0;
    public string Lane { get; private set; } = "";
    public string Item { get; private set; } = "";
    public double Cursor { get; private set; }
    public DirectorTrack? Track => Data.Tracks.FirstOrDefault(t => t.Id == Lane);
    public DirectorBlock? Block => Track?.Blocks.FirstOrDefault(b => b.Id == Item);
    public DirectorCamera? Camera => Lane == CameraRow ? Data.Camera : null;
    public DirectorShot? Shot => Camera?.Shots.FirstOrDefault(s => s.Id == Item);
    public JsonObject? Target => Entity(Track?.Target ?? Camera?.Target ?? "");
    public IReadOnlyList<string> Recovery => recovery;
    public IEnumerable<JsonObject> Entities => entities.Values;
    public JsonObject? Entity(string id) => entities.GetValueOrDefault(id);
    public JsonObject? Original(string id) => originals.GetValueOrDefault(id);
    public bool IsDirected(string id) => compiled.ContainsKey(id);
    public bool CanPaste => Target != null && (Track != null && copiedBlock != null || Camera != null && copiedShot != null);
    public bool Bound(string id) => Data.Camera?.Target == id || Data.Tracks.Any(t => t.Target == id);

    public DirectorSession(JsonObject scene, string selected)
    {
        Source = scene;
        var data = DirectorSequence.Read(scene);
        DirectorCompiler.Validate(data);
        foreach (var track in data.Tracks) previousTargets.Add(track.Target);
        if (data.Camera != null) previousTargets.Add(data.Camera.Target);
        entities = scene.Objects("entities").ToDictionary(o => o.S("id"));
        originals = entities.ToDictionary(pair => pair.Key, pair => pair.Value["animator"] as JsonObject);
        baseCamera = scene.S("camera");

        // Só retire um clipe antigo se ele ainda for exatamente o resultado da
        // sessão anterior. Uma edição independente passa a ser a nova base.
        bool Restore(string target, string label, bool enabled, JsonObject? original, string hash)
        {
            if (Entity(target) is not { } obj)
            {
                recovery.Add($"“{label}” foi removido. Escolha outro destino ou exclua a faixa.");
                return false;
            }
            if (!enabled) return false;
            if (DirectorCompiler.Fingerprint(obj, Original(target)) != hash)
            {
                recovery.Add($"O clipe de “{obj.S("name")}” mudou fora da sequência. A faixa foi desativada. Reative-a se quiser substituir o clipe.");
                return false;
            }
            originals[target] = original;
            managed.Add(target);
            return true;
        }
        var tracks = data.Tracks.Select(track =>
        {
            bool enabled = Restore(track.Target, track.Label, track.Enabled, track.Original, track.Hash);
            var obj = Entity(track.Target);
            return track with
            {
                Enabled = enabled,
                Label = obj?.S("name") ?? track.Label,
                Original = obj != null ? Original(track.Target) : track.Original
            };
        }).ToArray();
        var camera = data.Camera;
        if (camera != null)
        {
            var target = Entity(camera.Target);
            bool enabled = Restore(camera.Target, camera.Label, camera.Enabled, camera.Original, camera.Hash);
            if (camera.Enabled && camera.Shots.Length != 0 && baseCamera == camera.Target &&
                Entity(camera.Previous) is { } old && ActiveBase(old))
                baseCamera = camera.Previous;
            if (enabled && (target == null || !UsableCamera(target) ||
                camera.Shots.Length != 0 && scene.S("camera") != camera.Target))
            {
                recovery.Add("A câmera de saída mudou ou está sob controle do jogo. Escolha uma câmera disponível e reative as tomadas.");
                enabled = false;
            }
            camera = camera with
            {
                Enabled = enabled,
                Label = target?.S("name") ?? camera.Label,
                Original = target != null ? Original(camera.Target) : camera.Original,
                Previous = baseCamera
            };
        }
        Data = opened = data with { Tracks = tracks, Camera = camera };
        string first = Data.Tracks.FirstOrDefault(t => t.Target == selected)?.Id ??
            (Data.Camera != null ? CameraRow : Data.Tracks.FirstOrDefault()?.Id ?? "");
        Select(first);
        Compile();
    }

    public bool Active(JsonObject obj)
    {
        for (int i = 0; i <= 64; ++i)
        {
            if (!obj.B("active")) return false;
            if (obj.S("parent") == "") return true;
            if (Entity(obj.S("parent")) is not { } parent) return false;
            obj = parent;
        }
        return false;
    }
    public bool FirstPerson => entities.Values.FirstOrDefault(o => o["controller"] != null && Active(o))?["controller"].S("mode") == "first";
    bool ActiveBase(JsonObject obj) => obj["camera"] is JsonObject camera && camera.S("renderType") != "overlay" &&
        camera.B("enabled", true) && Active(obj);
    public bool UsableCamera(JsonObject obj) => ActiveBase(obj) && obj.S("parent") == "" &&
        obj["camera"].S("follow") == "" && !FirstPerson;
    public string? Advice()
    {
        if (Lane == "") return null;
        if (Target is not { } entity) return "Destino ausente. Escolha outro objeto e reative a faixa. Os blocos foram preservados.";
        if (Camera is { } program)
        {
            if (!UsableCamera(entity)) return "A saída exige uma câmera Base ativa na raiz, sem acompanhamento nem controle de primeira pessoa.";
            if (Shot is { Source: not "" } shot && Entity(shot.Source)?["camera"] == null)
                return "A câmera de origem foi removida. A pose capturada permanece disponível. Escolha outra câmera para recapturar.";
            if (!program.Enabled) return "Faixa de câmera desativada. A câmera anterior permanece em uso.";
            return "As tomadas usam a posição e a rotação capturadas. A lente é sempre a da câmera de saída.";
        }
        if (Track is not { } track) return null;
        if (!track.Enabled) return "Faixa desativada. O clipe anterior do objeto continua em uso.";
        if (IsDirected(track.Target) && (entity["stateMachine"].B("enabled") || entity["stateMachine"].B("suspendedByDirector")))
            return "A direção tem prioridade. O controlador de estados volta a funcionar quando esta faixa for desativada ou removida.";
        if (!Active(entity)) return "O objeto ou um dos pais está desativado. O jogo inicia o clipe quando o objeto é ativado.";
        if (entity["controller"] != null || entity["agent"] != null || entity["collider"].S("type") == "dynamic")
            return "O controle e a física do jogo também podem mover esse objeto. A prévia avalia somente os clipes.";
        if (Block?.Clip.A("keys").Count == 0) return "Bloco sem chaves. Use Editar chaves para criar o movimento.";
        if (Block is { } selected && selected.Clip.Objects("keys").Any(k =>
            k.S("track") == "opacity" && entity["mesh"] == null || k.S("track") == "intensity" && entity["light"] == null))
            return "O destino não tem malha ou luz para uma das propriedades do bloco. As chaves ficam preservadas.";
        if (track.Blocks.Length == 0) return "A faixa está vazia. Crie um clipe ou copie o clipe de outro objeto.";
        return null;
    }

    public void Select(string lane, string item = "", double? time = null)
    {
        Lane = lane;
        Item = item;
        editToken = "";
        if (time != null) Seek(time.Value);
    }
    public void Seek(double time) => Cursor = Math.Clamp(time, 0, Data.Duration);
    public void EndEdit() => editToken = "";
    public void SelectAt(double time)
    {
        Seek(time);
        Item = Camera?.Shots.LastOrDefault(s => s.Time <= Cursor)?.Id ??
            Track?.Blocks.LastOrDefault(b => b.Start <= Cursor && b.End + DirectorCompiler.Epsilon >= Cursor)?.Id ?? "";
        EndEdit();
    }
    public void Jump(bool forward)
    {
        var times = Camera?.Shots.Select(s => s.Time) ?? Track?.Blocks.SelectMany(b => new[] { b.Start, b.End }) ?? [];
        double next = forward ? times.Where(t => t > Cursor + 1e-7).DefaultIfEmpty(Data.Duration).Min() :
            times.Where(t => t < Cursor - 1e-7).DefaultIfEmpty(0).Max();
        SelectAt(next);
    }

    Snapshot Take() => new(Data, Lane, Item, Cursor);
    void Commit(DirectorSequence data, string? lane = null, string? item = null, double? time = null, string token = "")
    {
        DirectorCompiler.Validate(data);
        var previous = Take();
        Data = data;
        try { Compile(); }
        catch
        {
            Data = previous.Data;
            Compile();
            throw;
        }
        if (token == "" || editToken != token)
        {
            undo.Add(previous);
            if (undo.Count > 80) undo.RemoveAt(0);
        }
        redo.Clear();
        Select(lane ?? Lane, item ?? Item, time ?? Cursor);
        editToken = token;
    }
    public void History(bool forward)
    {
        var from = forward ? redo : undo;
        if (from.Count == 0) return;
        (forward ? undo : redo).Add(Take());
        var old = from[^1];
        from.RemoveAt(from.Count - 1);
        Data = old.Data;
        Select(old.Lane, old.Item, old.Time);
        Compile();
    }

    public void Resize(double duration, bool scale)
    {
        if (Math.Abs(duration - Data.Duration) < DirectorCompiler.Epsilon) return;
        if (!scale) { Commit(Data with { Duration = duration }, token: "duration"); return; }
        var ratio = duration / Data.Duration;
        var tracks = Data.Tracks.Select(t => t with
        {
            Blocks = t.Blocks.Select(b => b with { Start = b.Start * ratio, Duration = b.Duration * ratio }).ToArray()
        }).ToArray();
        var camera = Data.Camera;
        if (camera != null)
            camera = camera with { Shots = camera.Shots.Select(s => s with { Time = Math.Min(duration, s.Time * ratio), Blend = s.Blend * ratio }).ToArray() };
        Commit(Data with { Duration = duration, Tracks = tracks, Camera = camera }, time: Cursor * ratio, token: "duration");
    }
    public void Loop(bool loop)
    {
        if (loop != Data.Loop) Commit(Data with { Loop = loop });
    }
    static string Clean(string name)
    {
        string title = name.Trim();
        if (title.Length is 0 or > 256) throw new InvalidDataException("Use um nome de 1 a 256 caracteres.");
        return title;
    }
    DirectorTrack NewTrack(JsonObject entity)
    {
        string id = entity.S("id");
        var original = Original(id);
        DirectorBlock[] blocks = [];
        if (original != null && original.A("keys").Count > 0)
        {
            double duration = Math.Min(3600, original.N("duration", 2) * (original.B("pingpong") ? 2 : 1));
            blocks = [new DirectorBlock(Id(), entity.S("name"), 0, duration, 1, false, original.DeepClone().AsObject())];
        }
        return new(Id(), id, entity.S("name"), true, original,
            DirectorCompiler.Fingerprint(entity, original), blocks);
    }
    public void AddTrack(string id)
    {
        if (Entity(id) is not { } entity) throw new InvalidDataException("Escolha um objeto da cena.");
        var track = NewTrack(entity);
        double end = track.Blocks.FirstOrDefault()?.End ?? 0;
        var data = Data with { Tracks = [.. Data.Tracks, track], Duration = Math.Max(Data.Duration, end) };
        Commit(data, track.Id, track.Blocks.FirstOrDefault()?.Id ?? "", 0);
    }
    public void ImportAll()
    {
        var tracks = Entities.Where(o => !Bound(o.S("id")) && Original(o.S("id")).A("keys").Count > 0).Select(NewTrack).ToArray();
        if (tracks.Length == 0) throw new InvalidDataException("A cena não tem outros clipes com chaves disponíveis.");
        double end = tracks.Max(t => t.Blocks[0].End);
        Commit(Data with { Tracks = [.. Data.Tracks, .. tracks], Duration = Math.Max(Data.Duration, end) },
            tracks[0].Id, tracks[0].Blocks[0].Id, 0);
    }
    void Replace(DirectorTrack track, string? item = null, double? time = null, string token = "")
    {
        var tracks = Data.Tracks.Select(existing => existing.Id == track.Id ? track : existing).ToArray();
        double end = track.Blocks.LastOrDefault()?.End ?? 0;
        if (Math.Abs(end - DirectorCompiler.Maximum) < DirectorCompiler.Epsilon) end = DirectorCompiler.Maximum;
        Commit(Data with { Tracks = tracks, Duration = Math.Max(Data.Duration, end) }, track.Id, item, time, token);
    }
    public void MoveTrack(int step)
    {
        var list = Data.Tracks.ToList();
        int i = list.FindIndex(t => t.Id == Lane);
        if (i < 0 || i + step < 0 || i + step >= list.Count) return;
        (list[i + step], list[i]) = (list[i], list[i + step]);
        Commit(Data with { Tracks = list.ToArray() });
    }
    public void Enable(bool enabled)
    {
        if (Target == null && enabled) throw new InvalidDataException("Ligue a faixa a outro objeto antes de ativá-la.");
        if (Camera != null)
        {
            if (enabled && !UsableCamera(Target!)) throw new InvalidDataException("Selecione uma câmera raiz ativa sem acompanhamento.");
            Commit(Data with { Camera = Camera with { Enabled = enabled } });
        }
        else if (Track != null) Replace(Track with { Enabled = enabled });
    }
    public void Rebind(string id)
    {
        if (Entity(id) is not { } entity) throw new InvalidDataException("O destino não existe mais.");
        if (Target == entity) return;
        var original = Original(id);
        var hash = DirectorCompiler.Fingerprint(entity, original);
        if (Track != null) Replace(Track with { Target = id, Label = entity.S("name"), Original = original, Hash = hash });
        else if (Camera != null)
        {
            if (!UsableCamera(entity)) throw new InvalidDataException("A saída precisa de uma câmera raiz ativa sem acompanhamento.");
            Commit(Data with { Camera = Camera with { Target = id, Label = entity.S("name"), Original = original, Hash = hash } });
        }
    }
    public void RemoveLane()
    {
        if (Camera != null) Commit(Data with { Camera = null }, Data.Tracks.FirstOrDefault()?.Id ?? "", "");
        else if (Track != null)
        {
            var tracks = Data.Tracks.Where(t => t.Id != Lane).ToArray();
            Commit(Data with { Tracks = tracks }, tracks.FirstOrDefault()?.Id ?? (Data.Camera != null ? CameraRow : ""), "");
        }
    }

    public void AddBlock(JsonObject clip, string name, double at, DirectorBlock? copy = null)
    {
        if (Track is not { } track) throw new InvalidDataException("Selecione uma faixa de objeto.");
        var block = copy ?? new DirectorBlock(Id(), Clean(name), at,
            Math.Min(3600, clip.N("duration", 2) * (clip.B("pingpong") ? 2 : 1)), 1, false, clip.DeepClone().AsObject());
        double start = Math.Max(0, at);
        foreach (var other in track.Blocks)
        {
            if (other.End <= start + DirectorCompiler.Epsilon) continue;
            if (start + block.Duration <= other.Start + DirectorCompiler.Epsilon) break;
            start = other.End;
        }
        block = block with { Id = Id(), Start = start, Clip = copy == null ? block.Clip : block.Clip.DeepClone().AsObject() };
        var blocks = track.Blocks.Append(block).OrderBy(b => b.Start).ToArray();
        Replace(track with { Blocks = blocks }, block.Id, block.Start);
    }
    public void EditBlock(DirectorBlock block, string token = "")
    {
        if (Track is not { } track || !track.Blocks.Any(b => b.Id == block.Id)) return;
        bool moved = Block?.Id != block.Id || Block.Start != block.Start;
        block = block with { Name = Clean(block.Name) };
        var blocks = track.Blocks.Select(b => b.Id == block.Id ? block : b).OrderBy(b => b.Start).ToArray();
        Replace(track with { Blocks = blocks }, block.Id, moved ? block.Start : null, token);
    }
    public void AddCamera(string id)
    {
        if (Data.Camera != null) { Select(CameraRow); return; }
        if (Entity(id) is not { } obj || !UsableCamera(obj)) throw new InvalidDataException(
            "Escolha uma câmera raiz ativa sem acompanhamento. O controle em primeira pessoa também controla a câmera do jogo.");
        var original = Original(id);
        var program = new DirectorCamera(id, obj.S("name"), true, original, DirectorCompiler.Fingerprint(obj, original), baseCamera, []);
        Commit(Data with { Camera = program }, CameraRow, "", 0);
    }
    public void PutShot(DirectorShot shot, string token = "")
    {
        if (Data.Camera is not { } camera) throw new InvalidDataException("Crie uma faixa de câmera.");
        shot = shot with { Name = Clean(shot.Name) };
        var shots = camera.Shots.Where(s => s.Id != shot.Id).Append(shot).OrderBy(s => s.Time).ToArray();
        Commit(Data with { Camera = camera with { Shots = shots }, Duration = Math.Max(Data.Duration, shot.Time) },
            CameraRow, shot.Id, shot.Time, token);
    }
    public void Duplicate()
    {
        if (Block is { } block) AddBlock(block.Clip, block.Name, block.End, block);
        else if (Camera != null && Shot is { } shot)
        {
            double next = shot.Time + 1;
            while (Camera.Shots.Any(s => Math.Abs(s.Time - next) < DirectorCompiler.Epsilon)) next += 1;
            PutShot(shot with { Id = Id(), Time = next });
        }
    }
    public void Copy(bool cut)
    {
        if (Block == null && Shot == null) return;
        copiedBlock = Block;
        copiedShot = Shot;
        if (cut) RemoveItem();
    }
    public void Paste()
    {
        if (!CanPaste) throw new InvalidDataException("Para colar, selecione uma faixa do mesmo tipo com um destino válido.");
        if (copiedBlock is { } block) AddBlock(block.Clip, block.Name, Cursor, block);
        else if (copiedShot is { } shot)
            PutShot(shot with { Id = Id(), Time = Cursor, Position = [.. shot.Position], Rotation = [.. shot.Rotation] });
    }
    public void RemoveItem()
    {
        if (Shot != null && Camera != null)
            Commit(Data with { Camera = Camera with { Shots = Camera.Shots.Where(s => s.Id != Item).ToArray() } }, item: "");
        else if (Track != null && Block != null) Replace(Track with { Blocks = Track.Blocks.Where(b => b.Id != Item).ToArray() }, "");
    }

    void Compile()
    {
        compiled.Clear();
        foreach (var track in Data.Tracks)
        {
            if (!track.Enabled || Entity(track.Target) is not { } entity) continue;
            if (DirectorCompiler.ObjectClip(Data, track, entity) is { } clip)
            {
                compiled[track.Target] = clip;
            }
        }
        if (Data.Camera is { Enabled: true } program && Entity(program.Target) is { } camera && UsableCamera(camera) &&
            DirectorCompiler.CameraClip(Data, program, camera) is { } output)
        {
            compiled[program.Target] = output;
        }
    }
    public JsonObject Build(bool withMetadata)
    {
        JsonObject scene = [];
        foreach (var (field, value) in Source)
            if (field != "director") scene[field] = value?.DeepClone();
        var actors = scene.Objects("entities").ToDictionary(o => o.S("id"));
        foreach (var id in managed)
        {
            if (Original(id) is { } original) actors[id]["animator"] = original.DeepClone();
            else actors[id].Remove("animator");
        }
        foreach (var (id, clip) in compiled) actors[id]["animator"] = clip.DeepClone();
        // O jogador exportado só precisa dos clipes compilados. A prioridade
        // sobre a máquina de estados persiste no objeto mesmo sem director.
        foreach (var (id, actor) in actors)
        {
            if (actor["stateMachine"] is not JsonObject graph) continue;
            if (compiled.ContainsKey(id) && graph.B("enabled"))
            {
                graph["enabled"] = false;
                graph["suspendedByDirector"] = true;
            }
            else if (!compiled.ContainsKey(id) && previousTargets.Contains(id) && graph.B("suspendedByDirector"))
            {
                graph["enabled"] = true;
                graph.Remove("suspendedByDirector");
            }
        }
        var camera = Data.Camera;
        scene["camera"] = camera != null && compiled.ContainsKey(camera.Target) ? camera.Target : baseCamera;
        if (!withMetadata || Data.Tracks.Length == 0 && camera == null) return scene;
        string Signature(string id, string fallback) => actors.TryGetValue(id, out var actor)
            ? DirectorCompiler.Fingerprint(actor, actor["animator"] as JsonObject) : fallback;
        var tracks = Data.Tracks.Select(track => track with { Hash = Signature(track.Target, track.Hash) }).ToArray();
        if (camera != null) camera = camera with { Hash = Signature(camera.Target, camera.Hash) };
        scene["director"] = (Data with { Tracks = tracks, Camera = camera }).Write();
        return scene;
    }
}

internal sealed class DirectorPreview
{
    public readonly JsonObject Scene;
    readonly List<(JsonObject Target, AnimationClip Clip, bool Directed)> active = [];
    public DirectorPreview(DirectorSession session)
    {
        Scene = session.Build(false);
        foreach (var entity in Scene.Objects("entities"))
        {
            if (entity["animator"] is not JsonObject animator || !animator.B("auto") || !session.Active(entity)) continue;
            active.Add((entity, new AnimationClip(entity, animator), session.IsDirected(entity.S("id"))));
        }
    }
    public void Seek(double time)
    {
        foreach (var (obj, clip, directed) in active)
            clip.Preview(obj, time, !directed);
    }
}
