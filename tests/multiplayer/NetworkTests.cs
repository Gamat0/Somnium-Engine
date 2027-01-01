// SPDX-License-Identifier: MIT
using System.Net;
using System.Text.Json.Nodes;
using System.Diagnostics;
using Somnium.Windows;

var tests = 0;
void Check(bool ok, string label)
{
    if (!ok) throw new InvalidDataException(label);
    tests++;
    Console.WriteLine("OK  " + label);
}
async Task Until(Func<bool> condition)
{
    var watch = Stopwatch.StartNew();
    while (!condition())
    {
        if (watch.ElapsedMilliseconds > 4500) throw new TimeoutException("Tempo de sincronização excedido.");
        await Task.Delay(5);
    }
}
async Task Reject(Func<Task> action, string label)
{
    bool rejected = false;
    try { await action(); }
    catch (Exception e) when (MatchWire.NetworkFailure(e) || e is FormatException) { rejected = true; }
    Check(rejected, label);
}

string root = Path.Combine(args[0],"build","d3d12");
string runtime = Path.Combine(root,"Runtime");
var project = JsonNode.Parse(File.ReadAllText(Path.Combine(root,"Library","flat.somnium")))!.AsObject();
string script = """
using Somnium;
public class Rede : SomniumBehaviour
{
    void Update()
    {
        var p = Multiplayer.GetPlayer(1);
        if (p.joinedThisFrame) Game.AddScore(10);
        if (p.leftThisFrame) Game.AddScore(100);
        if (p.GetButtonDown("Jump")) Game.AddScore(1);
        if (p.GetButtonUp("Jump")) Game.AddScore(2);
        var v = transform.position;
        var local = Multiplayer.GetPlayer(0);
        v.x += p.GetAxisRaw("Horizontal");
        v.y += local.GetAxisRaw("Horizontal");
        transform.position = v;
        Game.Show(p.name + " / " + Multiplayer.playerCount + " / "
            + Mathf.RoundToInt(p.GetAxis("Horizontal") * 1000) + " / "
            + Mathf.RoundToInt(local.GetAxis("Horizontal") * 1000) + " / " + Input.GetAxisRaw("Horizontal"), 1);
    }
}
""";
var scene = project["scenes"]![0]!;
var catalog = JsonNode.Parse(File.ReadAllText(Path.Combine(root, "Library", "catalog.json")))!;
var rotor = catalog["entity"]!.DeepClone();
rotor["name"] = "Rotor";
rotor["collider"] = catalog["defaults"]!["collider"]!.DeepClone();
rotor["collider"]!["type"] = "dynamic";
rotor["collider"]!["angularVelocity"] = new JsonArray(0, 0, Math.PI);
rotor["collider"]!["interpolation"] = "interpolate";
scene["entities"]!.AsArray().Add(rotor);
string sid = scene["id"]!.ToString();
var codeId = Guid.NewGuid().ToString();
project["scripts"]!.AsArray().Add(new JsonObject { ["name"]="Rede.cs", ["id"]=codeId, ["code"]=script });
scene["entities"]![0]!["components"] = new JsonArray(new JsonObject {
    ["id"]=Guid.NewGuid().ToString(), ["script"]=codeId, ["enabled"]=true, ["values"]=new JsonObject()
});
var sig = MatchRoom.Signature(project, sid);
using var host = MatchRoom.Listen(IPAddress.Loopback, 0, sig, "Luz", false);
var ticket = MatchInvite.Parse(host.Invite!.ToString());
Check(ticket == host.Invite, "Convite de sessão lido sem alterar endereço, porta e certificado.");
await Reject(()=>Task.FromResult(MatchInvite.Parse(ticket.ToString().Replace("127.0.0.1", "0.0.0.0"))), "Endereço de escuta genérico recusado.");
await Reject(()=>MatchRoom.Join(ticket with { Pin = new string('0',64) }, sig, "Azul"), "Certificado diferente recusado.");
await Reject(()=>MatchRoom.Join(ticket with { Ticket = new string('0',32) }, sig, "Azul"), "Chave diferente recusada.");
await Reject(()=>MatchRoom.Join(ticket, "outro", "Azul"), "Projeto divergente recusado.");
using var owner = new NativeSession(runtime) { Muted = true, Room = host };
var log = new List<string>();
owner.Log += (t,b) => { if (b) log.Add(t); };
await owner.StartAsync(project);
var input = new GameInput();
double Axis(NativeSession s, int n) => s.Scene["entities"]![0]!["position"]![n]!.GetValue<double>();
double Score(NativeSession s) => s.State["score"]!.GetValue<double>();
await owner.TickAsync(2,input);
var guest = await MatchRoom.Join(ticket, sig, "Maré");
host.Publish(owner);
using var mirror = await NativeSession.Mirror(guest, project, true);
Check(owner.BodyMotion?.Count == 1 && JsonNode.DeepEquals(owner.BodyMotion, mirror.BodyMotion),
    "O convidado recebe o giro no instantâneo inicial.");
Check(guest.Slot == 1 && guest.Roster.Length == 2 && JsonNode.DeepEquals(owner.Scene,mirror.Scene), "Entrada durante partida com cena inicial e lista sincronizadas.");
async Task Update()
{
    var seq = host.Sequence;
    await Until(()=>{ guest.Pump(mirror); return guest.Sequence == seq; });
    Check(JsonNode.DeepEquals(owner.State,mirror.State) && JsonNode.DeepEquals(owner.Hud,mirror.Hud) &&
        JsonNode.DeepEquals(owner.BodyMotion, mirror.BodyMotion) && JsonNode.DeepEquals(owner.Scene,mirror.Scene),
        "Estado, cena, giro e interface sincronizados no quadro " + seq);
}
async Task Send(GameInput controls)
{
    long before = host.ReceivedBytes;
    guest.SendControls(controls);
    await Until(()=>host.ReceivedBytes > before);
    await Until(()=>{
        var sample = host.Sample(new GameInput(), false, out _).seats.Single(s=>s.slot==1);
        return sample.held.ToHashSet().SetEquals(controls.Held);
    });
}
var pad = new GameInput();
pad.Press(Keys.D); pad.Press(Keys.Space); input.Press(Keys.A);
await Send(pad);
await owner.TickAsync(3,input);
await Update();
Check(Score(owner)==11 && Axis(owner,0)==3 && Axis(owner,1)==-3 && owner.State["message"]!.ToString().Contains("Maré / 2"), "Controles separados, nome e borda única após três passos.");
Check(owner.State["message"]!.ToString().Contains(" / 150 / -150 / "), "Avanço suave independente em sentidos opostos para os dois participantes.");
Check(host.Delay(1)>=0,"Medição de ida e volta sem sincronizar relógios.");
host.LockRoom(true);
await Reject(()=>MatchRoom.Join(ticket,sig,"Sol"),"O anfitrião pode fechar as vagas sem interromper a partida.");
host.LockRoom(false);
host.Renew();
await Reject(()=>MatchRoom.Join(ticket,sig,"Sol"),"Renovar o convite invalida a credencial anterior.");
ticket=MatchInvite.Parse(host.Invite!.ToString());
Check(host.Roster.Length==2 && guest.Connected,"A troca de convite preserva as conexões estabelecidas.");
pad.Clear(); input.Clear();
await Send(pad);
await owner.TickAsync(2,input);
await Update();
Check(Score(owner)==13 && Axis(owner,0)==3, "Soltar o botão remoto emite a borda uma vez.");
host.Paused=true;host.Publish(owner);
await Update();
Check(guest.Paused, "Pausa do anfitrião replicada.");
await owner.TickAsync(1, input);
await Update();
Check(guest.Paused && mirror.BodyMotion?.Count == 1, "Passo manual replicado durante a pausa.");
host.Paused=false;
owner.ResetMotion();
host.Publish(owner);
await Update();
Check(!guest.Paused && mirror.BodyMotion == null, "Retomar sem quadro não repete um giro antigo.");
await owner.TickAsync(1, input);
await Update();
Check(mirror.BodyMotion?.Count == 1, "O primeiro quadro depois da pausa restaura a interpolação.");
await owner.RestartAsync();
await Update();
Check(!guest.Paused && Axis(mirror,0)==0, "Reinício sincronizado.");
using var third = await MatchRoom.Join(ticket,sig,"Sol");
using var fourth = await MatchRoom.Join(ticket,sig,"Íris");
Check(third.Slot==2 && fourth.Slot==3, "Vagas simultâneas até quatro jogadores.");
await Reject(()=>MatchRoom.Join(ticket,sig,"Extra"),"Quinta vaga recusada.");
host.Disconnect(1);
await Until(()=>!guest.Connected);
await owner.TickAsync(1,input);
Check(Score(owner)==100, "Desconexão dispara saída e limpa comandos.");
using var replacement = await MatchRoom.Join(ticket,sig,"Aurora");
Check(replacement.Slot==1, "Reconexão reutiliza a vaga livre.");
await owner.TickAsync(1,input);
Check(Score(owner)==110 && log.Count==0, "Novo jogador recebe sua própria entrada.");
var malformed = new GameInput { Pad = [2,0] };
replacement.SendControls(malformed);
await Until(()=> !replacement.Connected);
Check(host.Roster.Length==3,"Entrada inválida isola a conexão e mantém a sala.");
using var local = MatchRoom.Local("Azul");
using var split = new NativeSession(runtime) { Muted=true, Room=local };
await split.StartAsync(project);
input.Press(Keys.Left);input.Press(Keys.D);input.Press(Keys.Enter);
await split.TickAsync(4,input);
Check(Axis(split,0)==-4 && Axis(split,1)==4 && Score(split)==11,"Teclado dividido com WASD, setas e Enter.");
using var together = MatchRoom.Local("Azul", true);
using var shared = new NativeSession(runtime) { Muted=true, Room=together };
await shared.StartAsync(project);
input.Clear();input.Press(Keys.Right);
await shared.TickAsync(1,input);
Check(Axis(shared,1)==0 && shared.State["message"]!.ToString().EndsWith("/ 1"), "Entrada compartilhada controla também jogos de um personagem.");
Console.WriteLine(tests+" verificações de multiplayer aprovadas.");
