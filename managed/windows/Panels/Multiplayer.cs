// SPDX-License-Identifier: MIT
using System.Net;

namespace Somnium.Windows;

internal sealed record MatchRequest(MatchRole Role, string Name, int Count, bool Shared,
    IPAddress Address, int Port, string Invitation);

// A mesma janela acompanha o editor e o executável exportado.
internal sealed class MatchWindow : Form
{
    readonly Func<MatchRequest, CancellationToken, Task<MatchRoom>> start;
    readonly Func<Task> leave;
    readonly Surface page = new() { BackColor = Chrome.Body };
    readonly Label status = Caption("", 610, 34, Chrome.Text, 13);
    readonly System.Windows.Forms.Timer refresh = new() { Interval = 350 };
    readonly CancellationTokenSource cancel = new();
    readonly string title;
    MatchRoom? room;
    MatchRole mode;
    bool working, shared;
    string playerName, invitation = "";
    int count = 2, address, port;
    readonly IPAddress[] interfaces = MatchInvite.Addresses();
    Label? traffic;
    string rosterSignature = "";
    readonly Dictionary<int, Label> timings = [];

    internal MatchWindow(string title, MatchRoom? active, bool share,
        Func<MatchRequest, CancellationToken, Task<MatchRoom>> connect, Func<Task> leaveRoom)
    {
        this.title = title;
        start = connect;
        leave = leaveRoom;
        shared = share;
        room = active;
        playerName = "Jogador";
        Text = "Multiplayer   ·   Somnium";
        Font = Face(13);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MinimizeBox = MaximizeBox = ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        AutoScaleMode = AutoScaleMode.None;
        BackColor = Chrome.Black;
        ForeColor = Chrome.Light;
        ClientSize = new(656, 458);
        this.Add(Caption("Multiplayer", 214, 40, Chrome.Light, 21, true), 22, 7);
        var name = this.Add(Caption(title, 376, 40, Chrome.Text, 13), 256, 9);
        name.TextAlign = ContentAlignment.MiddleRight;
        this.Add(page, 0, 55);
        page.Size = new(656, 353);
        this.Add(status, 22, 416);
        KeyPreview = true;
        KeyDown += (_, e) => { if (e.KeyCode == Keys.Escape) { e.SuppressKeyPress = true; Close(); } };
        FormClosing += (_, e) => { if (working) { cancel.Cancel(); e.Cancel = true; } };
        FormClosed += (_, _) => refresh.Stop();
        refresh.Tick += (_, _) => MonitorRoom();
        RenderPage();
        refresh.Start();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { refresh.Dispose(); cancel.Dispose(); }
        base.Dispose(disposing);
    }

    Label Line(string text, int x, int y, int w = 610, int h = 25, bool bold = false, Color? tint = null, float px = 13)
    {
        var label = page.Add(Caption(text, w, h, tint ?? Chrome.Light, px, bold), x, y);
        label.TextAlign = ContentAlignment.MiddleLeft;
        label.UseMnemonic = false;
        return label;
    }
    Button ActionButton(string text, int x, int y, int width, Action action, bool selected = false, int h = 31)
    {
        var b = page.Add(Btn(text, width, action), x, y);
        b.Height = h;
        b.Font = Face(13, selected); b.ForeColor = Chrome.Light;
        b.BackColor = selected ? Chrome.Blue : Chrome.Button;
        b.FlatAppearance.MouseOverBackColor = selected ? Chrome.Active : Chrome.Over;
        b.FlatAppearance.BorderColor = Chrome.Split;
        b.FlatAppearance.BorderSize = 1;
        b.TabStop = true;
        b.UseMnemonic = false;
        return b;
    }
    TextBox Field(string label, string text, int x, int y, int w, int max)
    {
        var input = page.Add(Input(text, w), x, y);
        input.MaxLength = max;
        input.BackColor = Chrome.Field;
        input.ForeColor = Chrome.Light;
        input.BorderStyle = BorderStyle.FixedSingle;
        input.AccessibleName = label;
        return input;
    }
    ComboBox Options(string label, int x, int y, int w, string[] values, int index)
    {
        var pick = page.Add(new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            FlatStyle = FlatStyle.Flat,
            BackColor = Chrome.Field,
            ForeColor = Chrome.Light,
            Width = w,
            AccessibleName = label,
            Font = Face(14)
        }, x, y);
        pick.Items.AddRange(values); pick.SelectedIndex = index;
        return pick;
    }
    void Note(string text, bool error = false)
    {
        status.Text = text;
        status.ForeColor = error ? Chrome.Error : Chrome.Text;
    }
    void RenderPage()
    {
        page.SuspendLayout();
        try
        {
            AcceptButton = null;
            Empty(page);
            traffic = null;
            timings.Clear();
            if (room == null) Configure(); else ConnectedPage(room);
        }
        finally { page.ResumeLayout(true); }
    }

    internal void Tab(MatchRole role)
    {
        if (working || room != null) return;
        mode = role;
        RenderPage();
    }
    void Configure()
    {
        ActionButton("Neste computador", 22, 18, 204, () => Tab(MatchRole.Local), mode == MatchRole.Local);
        ActionButton("Criar sala na rede", 226, 18, 204, () => Tab(MatchRole.Host), mode == MatchRole.Host);
        ActionButton("Entrar com convite", 430, 18, 204, () => Tab(MatchRole.Guest), mode == MatchRole.Guest);
        Line("Seu nome", 22, 63, 376, 22, true);
        var who = Field("Seu nome", playerName, 22, 89, 374, 24);
        who.TextChanged += (_, _) => playerName = who.Text;
        if (mode == MatchRole.Guest)
        {
            Line("Conexão", 413, 63, 218, 22, true);
            Line("Rede local    /    TLS", 413, 88, 214, 25, false, Chrome.Text);
            Line("Convite do anfitrião", 22, 132, 500, 22, true);
            var link = Field("Convite do anfitrião", invitation, 22, 158, 610, 180);
            link.PlaceholderText = "Cole aqui o convite completo recebido do anfitrião";
            link.TextChanged += (_, _) => invitation = link.Text;
            Line("Use a mesma cópia do projeto ou do jogo. O anfitrião simula a partida e compartilha a cena. O seu computador envia os controles e desenha o resultado.", 22, 193, 603, 64, false, Chrome.Text, 14);
            Note("Entre apenas em salas de pessoas em quem você confia.");
        }
        else
        {
            Line("Jogadores", 414, 63, 214, 22, true);
            var size = Options("Jogadores", 414, 88, 218, ["2 jogadores", "3 jogadores", "4 jogadores"], count - 2);
            size.SelectedIndexChanged += (_, _) => count = size.SelectedIndex + 2;
            if (mode == MatchRole.Host)
            {
                Line("Endereço deste computador", 22, 124, 374, 22, true);
                var host = Options("Endereço local", 22, 149, 374, interfaces.Select(i => IPAddress.IsLoopback(i) ? "127.0.0.1   ·   Apenas neste PC" : i + "   ·   Rede local").ToArray(), address);
                host.SelectedIndexChanged += (_, _) => { address = host.SelectedIndex; NetworkNote(); };
                Line("Porta   ·   0 para automática", 414, 124, 216, 22, true);
                var number = page.Add(new NumericUpDown
                {
                    Width = 218,
                    Minimum = 0,
                    Maximum = 65535,
                    Value = port,
                    BackColor = Chrome.Field,
                    ForeColor = Chrome.Light,
                    AccessibleName = "Porta",
                    Font = Face(14),
                    BorderStyle = BorderStyle.FixedSingle
                }, 414, 149);
                number.ValueChanged += (_, _) => port = (int)number.Value;
                NetworkNote();
            }
            else
            {
                Line("J1    WASD e Espaço       J2    Setas e Enter", 22, 120, 610, 26, true);
                Line("Use os controles Xbox 1 a 4 nas vagas correspondentes. J3 e J4 precisam de controle.", 22, 147, 610, 33, false, Chrome.Text);
                Note("A partida local funciona sem abrir uma conexão de rede.");
            }
            Line("Como o jogo recebe os comandos", 22, 191, 610, 22, true);
            var controls = Options("Controles", 22, 217, 610, ["Individuais    ·    Um personagem por jogador, via C#", "Compartilhados    ·    Todos controlam o mesmo personagem"], shared ? 1 : 0);
            controls.SelectedIndexChanged += (_, _) => shared = controls.SelectedIndex == 1;
        }
        Line("Iniciar uma sala substitui a partida em andamento. O projeto fica preservado.", 22, 253, 610, 34, false, Chrome.Text, 12.7f);
        ActionButton("Cancelar", 321, 300, 120, Close);
        AcceptButton = ActionButton(mode switch
        {
            MatchRole.Host => "Criar sala",
            MatchRole.Guest => "Entrar na partida",
            _ => "Iniciar partida local"
        }, 449, 300, 183, () => Execute(false), true);
    }

    void NetworkNote() => Note(address == 0 ? "Para jogar em dois computadores, escolha o IP da rede local." : "Compartilhe o convite somente com os participantes da rede local.");

    void ConnectedPage(MatchRoom match)
    {
        bool host = match.Role == MatchRole.Host;
        string heading = host ? "Sua sala na rede local" : match.Role == MatchRole.Guest ? "Conectado à sala" : "Partida no mesmo computador";
        Line(heading, 22, 12, 300, 36, true, Chrome.Light, 18);
        if (host) ActionButton(match.Locked ? "Reabrir vagas" : "Fechar vagas", 346, 14, 153, () =>
        {
            match.LockRoom(!match.Locked);
            RenderPage();
            Note(match.Locked ? "Somente quem já está na partida pode continuar." : "Novos jogadores podem entrar com o convite atual.");
        }, match.Locked, 28);
        Line("J" + (match.Slot + 1) + "   ·   Você", 523, 14, 105, 34, true, Accent);
        Line((match.Shared ? "Controles compartilhados" : "Controles individuais") + (host ? "    ·    " + match.Invite!.Address + "   /   Porta " + match.Invite.Port : ""), 22, 46, 610, 23, false, Chrome.Text);
        var roster = match.Roster;
        rosterSignature = Signature(roster);
        string[] colors = ["#49D7FA", "#FFBB62", "#90EDA4", "#ED96F0"];
        for (int slot = 0; slot < match.Capacity; slot++)
        {
            int index = slot, y = 82 + slot * 37;
            var entry = roster.FirstOrDefault(p => p.Slot == slot);
            Line("J" + (slot + 1), 24, y, 48, 32, true, entry == null ? Chrome.Quiet : Hex(colors[slot]), 14);
            Line(entry?.Name ?? "—", 75, y, 280, 32, entry != null, entry == null ? Chrome.Quiet : Chrome.Light, 14);
            if (entry == null) continue;
            string label = slot == match.Slot ? "Você" : slot == 0 ? "Anfitrião" : "Conectado";
            var state = Line(label, 367, y, 132, 32, false, Chrome.Text);
            if (host && slot != 0) timings[slot] = state;
            if (host && slot != 0) ActionButton("Desconectar", 507, y + 2, 125, () => { match.Disconnect(index); MonitorRoom(); }, false, 28);
        }
        traffic = Line("", 22, 236, 608, 38, false, Chrome.Text, 12.6f);
        if (host)
        {
            ActionButton("Copiar convite", 22, 300, 131, () =>
            {
                try { Clipboard.SetText(match.Invite!.ToString()); Note("Convite copiado. No outro computador, abra F6 e escolha Entrar com convite."); }
                catch (System.Runtime.InteropServices.ExternalException) { Note("A área de transferência está ocupada. Tente novamente.", true); }
            });
            ActionButton("Renovar convite", 159, 300, 138, () =>
            {
                match.Renew();
                Note("O convite anterior expirou. Use Copiar convite para compartilhar o novo.");
            });
        }
        ActionButton(host ? "Encerrar sala" : "Sair da sala", 305, 300, 163, () => Execute(true));
        AcceptButton = ActionButton("Voltar ao jogo", 476, 300, 156, Close, true);
        Note(host ? "F6 abre a sala de novo. Só o anfitrião pode pausar ou reiniciar." : "F6 abre esta janela durante a partida.");
        MonitorRoom();
    }
    static string Signature(PlayerLabel[] seats) => JsonSerializer.Serialize(seats);
    void MonitorRoom()
    {
        if (room == null || working || traffic == null) return;
        if (!room.Connected) { Note("A sala foi encerrada.", true); return; }
        if (Signature(room.Roster) != rosterSignature) { RenderPage(); return; }
        foreach (var (slot, label) in timings)
        {
            int delay = room.Delay(slot);
            label.Text = delay < 0 ? "Conectado" : $"Retorno   {delay} ms";
        }
        traffic.Text = room.Role == MatchRole.Local ? "Use os controles de cada vaga para jogar." : "Recebidos   " + (room.ReceivedBytes / 1024.0).ToString("N1") + " KiB       Enviados   " + (room.SentBytes / 1024.0).ToString("N1") + " KiB       Quadro de rede   " + room.Sequence;
    }
    async void Execute(bool exiting)
    {
        if (working) return;
        working = true; page.Enabled = false;
        Note(exiting ? "Saindo da sala…" : "Preparando a partida…");
        try
        {
            if (exiting) { await leave(); room = null; }
            else room = await start(new(mode, playerName, count, shared, interfaces[address], port, invitation), cancel.Token);
            working = false;
            if (exiting || mode != MatchRole.Host) Close();
            else RenderPage();
        }
        catch (OperationCanceledException) when (cancel.IsCancellationRequested) { working = false; Close(); }
        catch (Exception e)
        {
            Note(e is OperationCanceledException ? "O anfitrião não respondeu a tempo." : e is System.Security.Authentication.AuthenticationException or EndOfStreamException ?
                "Confira se o convite ainda pertence a esta sala." : e.Message, true);
        }
        finally { working = false; if (!IsDisposed) page.Enabled = true; }
    }
}
