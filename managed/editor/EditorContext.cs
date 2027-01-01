// SPDX-License-Identifier: MIT
using System.Text.Json;
using System.Text.Json.Nodes;
using Vec = System.Numerics.Vector3;

namespace Somnium.Editor;

[AttributeUsage(AttributeTargets.Method, AllowMultiple=false)]
public sealed class MenuItemAttribute(string path) : Attribute
{
    public string Path { get; } = path.Trim();
}

// A extensão opera sobre uma cópia da cena. Não há janela, sistema de arquivos
// ou referência ao objeto Studio nesta API.
public sealed class EditorObject
{
    internal readonly JsonObject Data;
    internal EditorObject(JsonObject data) => Data=data;
    public string Id => Data["id"]!.ToString();
    public bool Locked => Data["locked"]?.GetValue<bool>()==true;
    internal void Editable()
    {
        if(Locked)throw new InvalidOperationException("Desbloqueie "+Name+" antes de editá-lo.");
    }
    public string Name {get=>Data["name"]!.ToString();set{Editable();Data["name"]=value;}}
    public string Tag {get=>Data["tag"]?.ToString()??"";set{Editable();Data["tag"]=value;}}
    public string ParentId=>Data["parent"]?.ToString()??"";
    public bool Active {get=>Data["active"]?.GetValue<bool>()??true;set{Editable();Data["active"]=value;}}
    private Vec Read(string key)
    {
        var v=Data[key]!.AsArray();
        return new Vec(v[0]!.GetValue<float>(),v[1]!.GetValue<float>(),v[2]!.GetValue<float>());
    }
    private void Write(string key,Vec value)
    {
        Editable();
        Data[key]=new JsonArray(value.X,value.Y,value.Z);
    }
    public Vec Position {get=>Read("position");set=>Write("position",value);}
    public Vec Rotation {get=>Read("rotation");set=>Write("rotation",value);}
    public Vec Scale {get=>Read("scale");set=>Write("scale",value);}
    public void SetParent(EditorObject? parent)
    {
        Editable();
        Data["parent"]=parent?.Id??"";
    }
    public bool Has(string component)=>Data[component] is JsonObject;
    private JsonObject Component(string key)=>Data[key] as JsonObject??
        throw new InvalidOperationException(Name+" não tem o componente "+key+".");
    public T? Get<T>(string component,string key)
    {
        var v=Component(component)[key];
        return v==null?default:v.Deserialize<T>();
    }
    public void Set<T>(string component,string key,T value)
    {
        Editable();
        if(component=="prefabLink"||component=="script"||component=="behavior")
            throw new InvalidOperationException("Edite este vínculo pelo Inspetor.");
        Component(component)[key]=JsonSerializer.SerializeToNode(value);
    }
}

public sealed class EditorContext
{
    readonly JsonObject scene, templates, defaults, blank;
    readonly List<EditorObject> objects=[], selected=[];
    readonly JsonArray messages=[];
    public IReadOnlyList<EditorObject> Objects=>objects.AsReadOnly();
    public IReadOnlyList<EditorObject> Selection=>selected.AsReadOnly();
    public string SceneName=>scene["name"]!.ToString();
    public string Mode=>scene["mode"]!.ToString();
    public EditorObject? Find(string name)=>objects.FirstOrDefault(o=>o.Name==name);

    public EditorContext(JsonObject input)
    {
        scene=input["scene"]!.AsObject();
        var data=input["catalog"]!.AsObject();
        defaults=data["defaults"]!.AsObject();
        blank=data["entity"]!.AsObject();
        templates=JsonSerializer.SerializeToNode(Catalog.For(Mode=="2D",data["shapes"]!.Deserialize<string[]>()!))!.AsObject();
        var ids=input["selection"]!.AsArray().Select(s=>s!.ToString()).ToHashSet();
        foreach(var item in scene["entities"]!.AsArray().OfType<JsonObject>()){
            var obj=new EditorObject(item);
            objects.Add(obj);
            if(ids.Contains(obj.Id))selected.Add(obj);
        }
    }
    public void Select(params EditorObject[] values)
    {
        if(values.Any(o=>!objects.Contains(o)))throw new InvalidOperationException("Seleção inválida.");
        selected.Clear();selected.AddRange(values.Distinct());
    }
    public void Log(string text)
    {
        if(messages.Count<100)messages.Add(text[..Math.Min(text.Length,1024)]);
    }
    public EditorObject Create(string kind,string name)
    {
        if(objects.Count>=8192)throw new InvalidOperationException("O limite é de 8.192 objetos por cena.");
        var patch=templates[kind] as JsonObject??throw new InvalidOperationException("Modelo desconhecido, "+kind+".");
        var target=blank.DeepClone().AsObject();
        target["name"]=name;
        target["id"]=Guid.NewGuid().ToString("N");
        foreach(var (key,value) in patch)
        {
            if(value is JsonObject fields){
                target[key]??=defaults[key]?.DeepClone()??new JsonObject();
                foreach(var field in fields)target[key]![field.Key]=field.Value?.DeepClone();
            }
            else target[key]=value?.DeepClone();
        }
        scene["entities"]!.AsArray().Add(target);
        var obj=new EditorObject(target);
        objects.Add(obj);
        return obj;
    }
    public void AddComponent(EditorObject obj,string kind)
    {
        obj.Editable();
        if(obj.Data.ContainsKey(kind))return;
        if(kind is "behavior" or "script" || defaults[kind]==null)
            throw new InvalidOperationException("Componente indisponível, "+kind+".");
        obj.Data[kind]=defaults[kind]!.DeepClone();
    }
    public void Remove(EditorObject obj)
    {
        obj.Editable();
        if(obj.Id==scene["camera"]!.ToString()||objects.Any(o=>o.ParentId==obj.Id))
            throw new InvalidOperationException("Não é possível remover a câmera principal ou um objeto com filhos.");
        objects.Remove(obj);selected.Remove(obj);scene["entities"]!.AsArray().Remove(obj.Data);
    }
    public string Result()=>JsonSerializer.Serialize(new{scene,selection=selected.Select(o=>o.Id),messages});
}
