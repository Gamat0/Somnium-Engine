// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

// Os nomes persistidos não mudam com a tradução da interface. A tabela de
// envio usa a tecla original para manter um só caminho de execução por comando.
internal sealed class ShortcutMap
{
    internal sealed record Entry(string Id, string Group, string Name, Keys Default = Keys.None, int? SelectionSlot = null)
    {
        public bool StoresSelection => SelectionSlot != null && Id.StartsWith("saveSet", StringComparison.Ordinal);
    }
    const Keys C = Keys.Control, S = Keys.Shift;
    public static readonly Entry[] All = [
        new("new","Arquivo","Nova cena",C|Keys.N),new("open","Arquivo","Abrir projeto",C|Keys.O),
        new("save","Arquivo","Salvar",C|Keys.S),new("saveAs","Arquivo","Salvar como",C|S|Keys.S),
        new("export","Arquivo","Exportar jogo",C|S|Keys.B),new("reload","Arquivo","Recarregar pasta"),
        new("audit","Arquivo","Verificar projeto"),new("settings","Arquivo","Configurações do projeto"),
        new("undo","Editar","Desfazer",C|Keys.Z),new("redo","Editar","Refazer",C|Keys.Y),
        new("redoAlt","Editar","Refazer • alternativo",C|S|Keys.Z),new("duplicate","Editar","Duplicar",C|Keys.D),
        new("copy","Editar","Copiar seleção",C|Keys.C),new("paste","Editar","Colar seleção",C|Keys.V),
        new("pasteChild","Hierarquia","Colar como filho",C|S|Keys.V),
        new("pasteChildLocal","Hierarquia","Colar como filho mantendo posição local"),
        new("createEmpty","Hierarquia","Criar objeto vazio"),new("createChild","Hierarquia","Criar filho vazio"),
        new("visibility","Hierarquia","Ocultar ou revelar seleção"),new("isolate","Hierarquia","Alternar isolamento"),
        new("lockBranch","Hierarquia","Bloquear seleção e transformação do ramo"),
        new("emptyParent","Hierarquia","Criar pai vazio",C|S|Keys.G),
        new("defaultParent","Hierarquia","Definir como pai padrão"),
        new("clearParent","Hierarquia","Limpar pai padrão"),
        new("toRoot","Hierarquia","Mover para a raiz"),
        new("selectionSets","Hierarquia","Conjuntos de seleção",C|Keys.Alt|Keys.S),
        .. Enumerable.Range(0,10).SelectMany(i => new Entry[] {
            new($"saveSet{i}","Hierarquia",$"Guardar seleção {i}",C|S|(Keys.D0+i),i),
            new($"recallSet{i}","Hierarquia",$"Recuperar seleção {i}",C|(Keys.D0+i),i)
        }),
        new("invertSelection","Editar","Inverter seleção"),new("clearSelection","Editar","Limpar seleção"),
        new("selectChildren","Editar","Selecionar filhos"),new("selectPrefabRoot","Editar","Selecionar raiz do prefab"),
        new("previousSelection","Editar","Seleção anterior"),new("nextSelection","Editar","Próxima seleção"),
        new("select","Editar","Selecionar tudo",C|Keys.A),new("rename","Editar","Renomear",Keys.F2),
        new("delete","Editar","Excluir",Keys.Delete),new("find","Editar","Buscar na hierarquia",C|Keys.F),
        new("component","Editar","Adicionar componente",C|S|Keys.A),new("quick","Editar","Busca rápida",C|Keys.K),
        new("hand","Cena","Navegar",Keys.Q),new("move","Cena","Mover",Keys.W),
        new("rotate","Cena","Rotacionar",Keys.E),new("scale","Cena","Escalar",Keys.R),
        new("rect","Cena","Retângulo",Keys.T),new("transform","Cena","Transformar",Keys.Y),
        new("gridAlign","Cena","Alinhar seleção à grade"),new("gridOptions","Cena","Grade e encaixe"),
        new("gridToggle","Cena","Alternar encaixe"),
        new("vertexHold","Cena","Encaixar vértices enquanto segura"),new("vertexMode","Cena","Alternar encaixe de vértices"),
        new("frame","Cena","Enquadrar seleção",Keys.F),new("grid","Cena","Grade",Keys.G),
        new("followSelection","Cena","Acompanhar seleção",S|Keys.F),
        new("local","Cena","Eixos locais",Keys.X),new("home","Cena","Restaurar vista",Keys.Home),
        new("camera","Cena","Alinhar câmera à vista",C|S|Keys.F),
        new("projection","Cena","Alternar projeção",Keys.NumPad5),
        new("front","Cena","Vista frontal",Keys.NumPad1),new("side","Cena","Vista lateral",Keys.NumPad3),
        new("up","Cena","Vista superior",Keys.NumPad7),new("back","Cena","Vista traseira",C|Keys.NumPad1),
        new("other","Cena","Vista lateral oposta",C|Keys.NumPad3),new("bottom","Cena","Vista inferior",C|Keys.NumPad7),
        new("focusScene","Janela","Focar Cena"),new("focusGame","Janela","Focar Jogo"),
        new("focusInspector","Janela","Focar Inspetor"),new("focusHierarchy","Janela","Focar Hierarquia"),
        new("focusProject","Janela","Focar Projeto"),new("focusConsole","Janela","Focar Console"),
        new("maximize","Janela","Maximizar ou restaurar painel",S|Keys.Space),
        new("bookmarks","Cena","Favoritos de câmera",C|Keys.B),
        new("profiler","Janela","Profiler",Keys.F9),new("guide","Janela","Guia local",Keys.F1),
        new("play","Ferramentas","Entrar no modo de jogo",Keys.F5),new("playAlt","Ferramentas","Jogar • alternativo",C|Keys.P),
        new("pause","Ferramentas","Pausar ou continuar o jogo",C|S|Keys.P),
        new("step","Ferramentas","Avançar um quadro do jogo",C|Keys.Alt|Keys.P),
        new("compile","Ferramentas","Compilar scripts C#",C|Keys.Enter),
        new("multiplayer","Ferramentas","Multiplayer",Keys.F6),
        new("animation","Ferramentas","Animação"),new("states","Ferramentas","Controlador de animação"),
        new("director","Ferramentas","Direção de cena"),new("model","Ferramentas","Modelagem 3D"),
        new("logic","Ferramentas","Lógica visual"),new("splines","Ferramentas","Curvas e caminhos"),
        new("monitor","Ferramentas","Monitor C#"),new("maps","Ferramentas","Gerador de mapas de superfície"),
        new("layers","Janela","Camadas de renderização"),
        new("lod","Ferramentas","Níveis de detalhe (LOD)"),
        new("scatter","Ferramentas","Pincel de objetos"),
        new("composition","Cena","Compor cenas"),
        new("atlas","Ferramentas","Atlas de sprites"),new("componentTemplates","Ferramentas","Modelos de componente C#"),
        new("physics","Ferramentas","Física e navegação"),new("terrain","Ferramentas","Terreno e blocos"),
        new("shader","Ferramentas","Grafo de material"),new("effects","Ferramentas","Luzes e efeitos"),
        new("volumes","Ferramentas","Volumes e pós-processamento"),new("ui","Ferramentas","Interface do jogo"),
        new("sprites","Ferramentas","Editor de sprites"),new("audio","Ferramentas","Mixer de áudio"),
        new("replay","Ferramentas","Testes de jogo"),new("packages","Ferramentas","Gerenciador de pacotes"),
        new("frameDebug","Ferramentas","Depurar quadro"),new("workshop","Ferramentas","Extensões do editor")
    ];
    static readonly Dictionary<string, Entry> ById = All.ToDictionary(x => x.Id);
    static readonly Dictionary<Keys, Entry> Defaults = All.Where(x => x.Default != Keys.None).ToDictionary(x => x.Default);
    static Keys Standard(Entry entry, bool unity)
    {
        if (entry.Id == "visibility") return Keys.H;
        if (entry.Id == "isolate") return S | Keys.H;
        if (!unity) return entry.Id == "createChild" ? C | S | Keys.N : entry.Default;
        if (entry.SelectionSlot is int slot)
            return C | (entry.StoresSelection ? Keys.Alt : S) | (Keys.D0 + slot);
        return entry.Id switch
        {
            "createEmpty" => C | S | Keys.N, "createChild" => Keys.Alt | S | Keys.N,
            "lockBranch" => Keys.L,
            "invertSelection" => C | Keys.I, "clearSelection" => S | Keys.D,
            "selectChildren" => S | Keys.C, "selectPrefabRoot" => C | S | Keys.R,
            "previousSelection" => C | S | Keys.OemOpenBrackets, "nextSelection" => C | S | Keys.OemCloseBrackets,
            "vertexHold" => Keys.V, "vertexMode" => S | Keys.V,
            "gridToggle" => Keys.Oem5, "gridAlign" => C | Keys.Oem5, "gridOptions" => C | S | Keys.Oem5,
            "focusScene" => C | Keys.D1, "focusGame" => C | Keys.D2,
            "focusInspector" => C | Keys.D3, "focusHierarchy" => C | Keys.D4,
            "focusProject" => C | Keys.D5, "focusConsole" => C | S | Keys.C,
            "play" => C | Keys.P, "playAlt" => Keys.F5,
            _ => entry.Default
        };
    }
    sealed class Profile(bool unity)
    {
        public readonly Dictionary<string, Keys> Bindings = All.ToDictionary(x => x.Id, x => Standard(x, unity));
        public readonly Dictionary<Keys, Entry> Active = All.Where(x => Standard(x, unity) != Keys.None)
            .ToDictionary(x => Standard(x, unity));
    }
    Profile local = new(false), migration = new(true);
    public bool Unity { get; set; }
    Profile Current => Unity ? migration : local;
    Dictionary<string, Keys> bindings => Current.Bindings;
    Dictionary<Keys, Entry> active => Current.Active;
    public bool HierarchyOnly(string id) => !Unity && (id is "visibility" or "isolate" or "createChild") && !Customized(id);
    public bool Customized(string id) => this[id] != Standard(ById[id]);
    public Keys Standard(Entry entry) => Standard(entry, Unity);
    public void ResetCurrent()
    {
        if (Unity) migration = new(true);
        else local = new(false);
    }
    public Keys this[string id] => bindings[id];
    public Entry? Find(Keys key) => active.GetValueOrDefault(key);
    public static string KeyName(Keys data)
    {
        Keys code = data & Keys.KeyCode;
        string key = code switch
        {
            Keys.None => "",
            Keys.Delete => "Del",
            Keys.Back => "Backspace",
            Keys.Return => "Enter",
            Keys.Oem5 => "\\", Keys.Oem102 => "\\ (ABNT)",
            Keys.OemOpenBrackets => "[", Keys.OemCloseBrackets => "]",
            Keys.Space => "Espaço",
            >= Keys.D0 and <= Keys.D9 => ((int)code - (int)Keys.D0).ToString(),
            >= Keys.NumPad0 and <= Keys.NumPad9 => "Num " + ((int)code - (int)Keys.NumPad0),
            _ => code.ToString()
        };
        return ((data & Keys.Control) != 0 ? "Ctrl+" : "") + ((data & Keys.Alt) != 0 ? "Alt+" : "") + ((data & Keys.Shift) != 0 ? "Shift+" : "") + key;
    }
    public static bool Allowed(Keys data)
    {
        Keys k = data & Keys.KeyCode;
        if (data == Keys.None) return true;
        if ((data & ~(Keys.KeyCode | Keys.Control | Keys.Alt | Keys.Shift)) != 0 || k == Keys.F11) return false;
        if ((data & Keys.Alt) != 0 && k is Keys.F4 or Keys.Space) return false;
        if (data == (Keys.Control | Keys.Alt | Keys.Delete)) return false;
        return k is >= Keys.A and <= Keys.Z or >= Keys.D0 and <= Keys.D9 or >= Keys.F1 and <= Keys.F12
            or >= Keys.NumPad0 and <= Keys.NumPad9 or Keys.Delete or Keys.Home or Keys.End or Keys.Space or Keys.Enter or Keys.Back or Keys.OemOpenBrackets or Keys.OemCloseBrackets or Keys.Oem5 or Keys.Oem102;
    }
    public void Assign(string id, Keys key, bool swap = false)
    {
        if (!Allowed(key)) throw new InvalidDataException("Combinação reservada ou indisponível.");
        Keys old = this[id];
        if (old == key) return;
        var conflict = Find(key);
        if (conflict != null && !swap) throw new InvalidDataException("Já usado em " + conflict.Name + ".");
        active.Remove(old);
        if (conflict != null)
        {
            bindings[conflict.Id] = old;
            if (old != Keys.None) active[old] = conflict;
        }
        bindings[id] = key;
        if (key != Keys.None) active[key] = ById[id];
    }
    public ShortcutMap Clone()
    {
        var result = new ShortcutMap();
        foreach (bool unity in new[] { false, true })
        {
            result.Unity = unity;
            foreach (var pair in (unity ? migration : local).Bindings) result.Assign(pair.Key, pair.Value, true);
        }
        result.Unity = Unity;
        return result;
    }
    public string Menu(string standard)
    {
        if (standard.StartsWith('@') && bindings.TryGetValue(standard[1..], out var resolved)) return KeyName(resolved);
        foreach (var (key, row) in Defaults)
            if (KeyName(key) == standard) return KeyName(this[row.Id]);
        return standard;
    }
    public string Tip(string id, string label)
    {
        string key = KeyName(this[id]);
        return key == "" ? label : label + "   " + key.Replace("+", " + ");
    }
    public void Save(string path)
    {
        // O formato plano mantém os comandos locais legíveis pelas versões anteriores.
        var changes = new Dictionary<string, int>();
        if (Unity) changes["$unity"] = 1;
        foreach (var entry in All)
        {
            if (local.Bindings[entry.Id] != Standard(entry, false)) changes[entry.Id] = (int)local.Bindings[entry.Id];
            if (migration.Bindings[entry.Id] != Standard(entry, true))
                changes["unity:" + entry.Id] = (int)migration.Bindings[entry.Id];
        }
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string temp = path + "." + Id() + ".tmp";
        try
        {
            File.WriteAllText(temp, JsonSerializer.Serialize(changes, new JsonSerializerOptions { WriteIndented = true }));
            File.Move(temp, path, true);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }
    public static ShortcutMap Load(string path)
    {
        var map = new ShortcutMap();
        if (!File.Exists(path)) return map;
        if (new FileInfo(path).Length > 65536) throw new InvalidDataException("Arquivo de atalhos muito grande.");
        var keys = JsonSerializer.Deserialize<Dictionary<string, int>>(File.ReadAllText(path)) ?? throw new InvalidDataException("Arquivo de atalhos vazio.");
        map.ApplyChanges(keys);
        map.Unity = true;
        map.ApplyChanges(keys.Where(x => x.Key.StartsWith("unity:", StringComparison.Ordinal))
            .ToDictionary(x => x.Key[6..], x => x.Value));
        map.Unity = keys.GetValueOrDefault("$unity") == 1;
        return map;
    }
    void ApplyChanges(Dictionary<string, int> keys)
    {
        // Um novo padrão nunca toma uma tecla já personalizada em um perfil anterior.
        foreach (var (id, value) in keys)
            if (ById.ContainsKey(id) && Find((Keys)value) is { } prior && !keys.ContainsKey(prior.Id))
                Assign(prior.Id, Keys.None);
        foreach (string id in keys.Keys.Where(ById.ContainsKey)) Assign(id, Keys.None);
        foreach (var (id, value) in keys) if (ById.ContainsKey(id)) Assign(id, (Keys)value);
    }
}
