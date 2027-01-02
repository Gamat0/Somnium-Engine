# Multiplayer local e em rede no Windows

Abra **Tutoriais → Abrir projeto / Faróis do Céu** ou inicie `Somnium.exe --farois`. Com **F5**, duas pessoas podem dividir o teclado. Usem WASD e as setas, recolham os quatro núcleos dourados e mantenham os dois faróis ocupados juntos por 1,2 segundo. Espaço e Enter fazem os pilotos acenarem. O jogo HTML também funciona com este teclado dividido.

## Jogar no mesmo computador

1. Abra **Ferramentas → Multiplayer** ou pressione **F6**. Escolha **Neste computador**, nome, número de vagas e **Individuais**.
2. Clique em **Iniciar partida local**. A sala local não abre conexão de rede.
3. J1 usa WASD e Espaço. J2 usa as setas e Enter. O zero do teclado numérico corresponde à tecla E de J2. Controles XInput 1 a 4 também alimentam as respectivas vagas. J3 e J4 precisam de controles. A sala local considera todas as vagas escolhidas ocupadas.
4. Para um jogo antigo com um só personagem, escolha **Compartilhados**. As entradas de todos passam ao `Input` tradicional. Teclas opostas podem se anular.

## Criar uma sala entre computadores

1. Distribua cópias idênticas do jogo exportado no Windows. Todos abrem `Jogar.exe`. Para testar na mesma máquina, abra `Jogar.exe` duas vezes na mesma pasta. Se preferirem testar no editor, usem uma cópia idêntica do projeto em cada computador e escolham a mesma cena. Selecionar de novo o projeto no mesmo computador ativa a janela já aberta. O editor e o jogo compilado calculam assinaturas diferentes, por isso todos devem usar o mesmo formato.
2. No anfitrião, pressione **F6 → Criar sala na rede**. Escolha de duas a quatro vagas, incluindo o anfitrião. Para conectar máquinas diferentes, escolha o IPv4 da sua rede local. O padrão `127.0.0.1` serve para duas ou mais instâncias no próprio computador. Deixe a porta em zero para escolha automática, ou use um número de 1024 a 65535.
3. Em Faróis do Céu, escolha **Individuais**. Clique em **Criar sala** e depois em **Copiar convite**. Envie o texto completo somente aos participantes. Clique em **Voltar ao jogo**. Em rede cada participante pode usar WASD, setas ou o primeiro controle do próprio computador.
4. No computador convidado, pressione **F6 → Entrar com convite**. Informe seu nome, cole o convite e clique em **Entrar na partida**. Uma entrada bem-sucedida substitui a partida local atual. O convidado recebe a cena em andamento e pode jogar sem esperar um reinício.
5. Abra **F6** durante a partida para ver jogadores, tráfego e número do quadro de rede. O indicador de retorno no anfitrião inclui o tempo até o próximo envio dos controles do convidado. **Fechar vagas** bloqueia novas entradas, **Reabrir vagas** permite entradas e **Renovar convite** invalida a credencial anterior sem interromper a sessão. Para impedir o retorno de alguém com o convite antigo, renove o convite antes de desconectar essa pessoa.
6. Só o anfitrião pode pausar com P e reiniciar com R durante a pausa ou no fim do jogo. Fechar a janela de multiplayer mantém a partida. Ao sair da sala, o editor volta à edição e o Player reinicia em modo individual. Encerrar a sala desconecta os demais.

## Programar controles individuais

O componente abaixo move um objeto da cena em X e Z. Crie um arquivo `MovimentoEmEquipe.cs`, anexe uma instância a cada jogador e atribua índices diferentes no Inspetor. Um objeto que verifica a chegada de jogadores deve continuar ativo mesmo quando a vaga está livre. Para desativar um piloto inteiro, use um controlador de equipe em outro objeto, como no exemplo `Farol.cs`.

```csharp
using Somnium;

public class MovimentoEmEquipe : SomniumBehaviour
{
    [Range(0, 3)] public int vaga;
    public float velocidade = 4f;

    void Update()
    {
        var jogador = Multiplayer.GetPlayer(vaga);
        if (jogador.leftThisFrame) Debug.Log("A vaga " + vaga + " foi liberada.");
        if (jogador.joinedThisFrame) Debug.Log(jogador.name + " entrou.");
        if (!jogador.connected) return;

        var direcao = new Vector3(jogador.GetAxis("Horizontal"), 0,
            -jogador.GetAxis("Vertical"));
        transform.position += Vector3.ClampMagnitude(direcao, 1f) * velocidade * Time.deltaTime;
    }
}
```

- `Multiplayer.mode` indica `Offline`, `Local` ou `Lan`. `playerCount` conta as vagas ocupadas. No modo offline só a vaga zero recebe os controles comuns. Em rede a vaga zero pertence ao anfitrião.
- `Multiplayer.GetPlayer(0)` a `GetPlayer(3)` oferecem `name`, `connected`, `joinedThisFrame`, `leftThisFrame`, `GetAxis`, `GetButton`, `GetKey`, as transições `Down` e `Up`, `mousePosition`, `lookDelta` e `rightStick`. Percorra as quatro vagas e verifique `connected`, pois uma saída pode deixar uma lacuna. Os índices ficam disponíveis para quem entrar depois.
- `Multiplayer.sharedInput` indica se o `Input` reúne os comandos de todos. No modo individual ele lê a vaga zero. O exemplo usa `Multiplayer.GetPlayer` para ler cada vaga separadamente nos dois modos.
- Para jogar no navegador, programe os controles locais em `Input`, como em `Farol.cs`. A janela F6 e o transporte de rede pertencem ao editor e ao Player nativos.

## O que circula e o que fica local

O anfitrião mantém uma única simulação de física, scripts e regras. Os convidados enviam comandos. Eles recebem o estado inicial, alterações de cena, HUD, eventos de áudio e pausa, renderizados localmente em Direct3D 12. Não há execução de scripts recebidos pela conexão. O transporte separa eventos de gravação, preferências e Console. Dados exibidos deliberadamente na cena ou interface são visíveis a todos.

A conexão usa TCP e [SslStream do .NET](https://learn.microsoft.com/en-us/dotnet/core/extensions/sslstream-best-practices) com certificado temporário. O convite contém endereço, porta, impressão digital do certificado e uma credencial aleatória da sala. Proteja esse texto, inclusive na área de transferência. Aceite convites e projetos somente de pessoas de confiança. A Somnium não instala certificados de confiança nem altera o firewall. Confira se os computadores estão na mesma rede e se o Windows permite a conexão privada na porta escolhida.

A sessão usa IPv4 local, com um anfitrião e até três convidados. Não há servidor dedicado, migração de anfitrião, descoberta pública, relay, matchmaking, previsão do cliente ou compatibilidade com o protocolo de rede de terceiros. Atrasos afetam a resposta. Após 750 ms sem atualizações, o anfitrião neutraliza as entradas remotas. Uma conexão parada por 15 segundos ou incapaz de acompanhar a sequência é encerrada. Um quadro aceita até 8 MiB. Reconecte com o convite vigente para receber um novo estado. Os projetos devem conter os mesmos recursos e scripts instalados em todas as máquinas.

## Repetir as provas

Após `npm.cmd run native`, use `node tests/windows-multiplayer.mjs` para verificar o protocolo, a rejeição de credenciais, as quatro vagas, a pausa, o reinício e os controles. O comando abaixo abre instâncias de teste em loopback e registra trajetórias, placar e imagens em uma pasta nova. Acrescente `--squad` para três convidados, `--warp` para rasterização por software ou `--ship` para exportar o projeto, o HTML e o Player Windows. Repita a prova com `Windows/Jogar.exe` exportado em outra pasta de resultados.

```powershell
$exe = Resolve-Path 'dist/Windows-0.19.0/Somnium.exe'
Start-Process -FilePath $exe -WindowStyle Hidden -ArgumentList ('--test "' + $PWD + '/build/partida" --network-checks --squad') -Wait
```
