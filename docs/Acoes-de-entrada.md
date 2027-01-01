# Ações de entrada

Uma ação dá um nome a comandos alternativos. Por exemplo, a mesma esquiva pode ser acionada pela tecla Q, pelo botão lateral do mouse ou pelo botão Y de um controle. Você pode mudar esses comandos nas configurações sem editar o script.

## Configure uma esquiva

1. No editor Windows, abra **Arquivo → Configurar projeto → Entradas**.
2. Clique em **+ Nova ação** e troque o nome sugerido por `Esquiva`.
3. Use **Capturar** e pressione Q. Abra **Dispositivos** para acrescentar **Mouse lateral 1** e **Controle Y**. Marcar o mesmo dispositivo novamente remove o vínculo. Também é possível digitar `KeyQ,Mouse3,pad:y` diretamente.
4. Use **Aplicar** ou **Ctrl+Enter**. O projeto passa pela validação. **Ctrl+Z** desfaz o conjunto de alterações no editor. **Ctrl+S** grava o arquivo.
5. Crie `Esquiva.cs`, aplique o código abaixo e anexe o componente a um objeto visível. Inicie a prévia e mantenha Q pressionado. O objeto anda para a direita. Solte Q e confira as mensagens no Console.

```csharp
using Somnium;

public class Esquiva : SomniumBehaviour
{
    public float velocidade = 4f;

    void Update()
    {
        if (Input.GetButtonDown("Esquiva"))
            Debug.Log("Esquiva iniciada");
        if (Input.GetButton("Esquiva"))
            transform.Translate(velocidade * Time.deltaTime, 0, 0);
        if (Input.GetButtonUp("Esquiva"))
            Debug.Log("Esquiva encerrada");
    }
}
```

## O que cada método observa

| Estado | Ação | Tecla | Mouse |
| --- | --- | --- | --- |
| Mantida | `GetButton("Esquiva")` | `GetKey(KeyCode.Q)` | `GetMouseButton(3)` |
| Pressionada no passo | `GetButtonDown("Esquiva")` | `GetKeyDown("q")` | `GetMouseButtonDown(3)` |
| Solta no passo | `GetButtonUp("Esquiva")` | `GetKeyUp(KeyCode.Q)` | `GetMouseButtonUp(3)` |

Todos os métodos pertencem a `Input`. Os eventos duram um passo de simulação. Mais de um componente pode ler o mesmo evento em `FixedUpdate`, `Update` e `LateUpdate`. Quando o renderizador apresenta um quadro que reúne vários passos de simulação, o evento é consumido no primeiro deles.

Uma ação adicional continua ativa enquanto qualquer alternativa estiver pressionada. Se você segurar Q, apertar o botão lateral e soltar Q, a esquiva continua. `GetButtonUp` só dispara quando a última alternativa for solta. Um toque completo entre dois passos pode produzir `GetButtonDown` e `GetButtonUp` no mesmo passo. Nesse caso, `GetButton` já estará falso. Trocar de uma alternativa para outra entre duas amostras ativas conserva o estado da ação.

## Comandos disponíveis

| Dispositivo | Códigos |
| --- | --- |
| Letras e números | `KeyA` a `KeyZ`, `Digit0` a `Digit9`, `Numpad0` a `Numpad9` |
| Navegação | `ArrowLeft`, `ArrowRight`, `ArrowUp`, `ArrowDown`, `Home`, `End`, `PageUp`, `PageDown` |
| Edição e funções | `Space`, `Enter`, `Escape`, `Tab`, `Backspace`, `Delete`, `Insert`, `F1` a `F24` |
| Modificadores | `ShiftLeft`, `ControlLeft`, `AltLeft` e as variantes `Right` |
| Mouse | `Mouse0` esquerdo, `Mouse1` meio, `Mouse2` direito, `Mouse3` e `Mouse4` laterais |
| Controle A, B, X, Y | `pad:jump`, `pad:use`, `pad:fire`, `pad:y` |
| Direcional | `pad:up`, `pad:down`, `pad:left`, `pad:right` |
| Ombros e gatilhos | `pad:lb`, `pad:rb`, `pad:lt`, `pad:rt` |
| Voltar, iniciar e cliques dos analógicos | `pad:back`, `pad:start`, `pad:ls`, `pad:rs` |

O Windows consulta até quatro conectores XInput. O navegador consulta até oito controles expostos pela Gamepad API. O gatilho conta como botão a partir da metade do curso. Em um eixo analógico, você pode ler o curso inteiro. As letras A, B, X e Y representam posições e podem variar conforme o controle.

O editor, o navegador e o sistema operacional reservam alguns atalhos. P pausa o jogo e Esc pode fechar a prévia. Cliques consumidos pela interface do jogo podem não chegar à cena. Para conferir o código de uma tecla, use **Capturar**.

## Configurar um eixo

No Windows, abra **Editar → Preferências de projeto → Eixos de entrada**. No editor web, abra **Configurar projeto → Eixos**. A aba **Controles** também permite criar ações digitais. Para experimentar, crie o eixo abaixo.

1. Clique em **Novo eixo** e dê o nome `Deslocar`. Escolha **Teclado ou botão**.
2. Use `a` como negativo e `d` como positivo. Em alternativos, use `left` e `right`.
3. Defina a sensibilidade como 1,5 e a gravidade como 2. Ative **Zerar ao trocar de direção**.
4. Duplique a entrada. Preserve o nome e mude a cópia para **Eixo de controle**. Escolha o canal 0, todos os controles e zona morta de 0,16.
5. Na Web, clique em **Testar eixo** e mantenha D pressionado. A barra azul sobe aos poucos e a laranja chega ao máximo no primeiro passo. Clique fora do medidor para encerrar o teste.
6. Clique em **Aplicar** e salve o projeto. O mesmo nome agora aceita teclado e analógico. Para cada leitura, prevalece a entrada de maior valor absoluto. Em um empate prevalece a primeira da lista.

No C#, guarde as leituras em variáveis se precisar usá-las várias vezes.

```csharp
float suave = Input.GetAxis("Deslocar");
float direto = Input.GetAxisRaw("Deslocar");
transform.position += Vector3.right * suave * 4f * Time.deltaTime;
```

Em um eixo digital, a leitura direta vale −1, 0 ou 1. A leitura suavizada varia conforme as unidades por segundo de **Sensibilidade**. Ao soltar, **Gravidade** define a velocidade de retorno. Com **Zerar ao trocar de direção**, o eixo recomeça do zero quando você inverte o sentido. **Inverter** troca os sinais. Uma leitura não avança o tempo. O valor é calculado uma vez por passo, antes dos scripts.

| Fonte | Canais e comportamento |
| --- | --- |
| Teclado ou botão | Uma opção principal e uma alternativa para cada sentido. Aceita códigos físicos, nomes como `left shift` e a ação `Esquiva`. |
| Movimento do mouse | 0 e 1 para X e Y, 2 e 3 para roda vertical e horizontal. O deslocamento é multiplicado pela sensibilidade e pode passar de 1. Y cresce para cima. |
| Controle | 0 e 1 para o analógico esquerdo, 2 e 3 para o direito, 4 e 5 para os gatilhos. Canais extras dependem do navegador e do dispositivo. O sinal vertical bruto do controle cresce para baixo. |
| Dispositivo | 0 escolhe o sinal de maior magnitude. Os índices de 1 a 8 fixam uma posição. Os valores dentro da zona morta ficam em zero. |

Os padrões incluem `Horizontal`, `Vertical`, `Mouse X`, `Mouse Y`, `Mouse ScrollWheel`, `Fire1`, `Fire2`, `Fire3`, `Jump`, `Submit` e `Cancel`. Um eixo personalizado substitui apenas o grupo homônimo. Ao excluir todo o grupo, o padrão volta a funcionar. Se um script antigo precisar de resposta imediata para movimento, use `GetAxisRaw`. O controlador nativo mantém a resposta imediata.

## Mouse, texto, controles e toques

- `Input.GetMouseButton(0)`, `(1)` e `(2)` representam esquerdo, direito e meio, respectivamente. `KeyCode.Mouse1` e `mouse 1` indicam o direito. Para preservar os projetos da Somnium, o código físico `Mouse1` representa o meio e `Mouse2` o direito.
- `Input.mouseScrollDelta` fornece a roda sem o multiplicador do eixo. `Input.mousePosition` usa coordenadas normalizadas na API Somnium. `Input.mouseScreenPosition` usa pixels. O adaptador Unity converte `Input.mousePosition` para a posição em pixels.
- `Input.anyKey`, `Input.anyKeyDown` e `Input.inputString` informam os estados e o texto digitado na vista de jogo. Gravações de testes podem incluir esse texto. Evite digitar informações privadas durante uma gravação.
- `Input.GetJoystickNames()` lista os controles, com posições vazias até o último conectado. `KeyCode.JoystickButton0` aceita qualquer controle. `KeyCode.Joystick2Button0` restringe a leitura ao segundo.
- `Input.touchSupported`, `Input.touchCount`, `Input.GetTouch(i)` e `Input.touches` identificam contatos na vista do jogo. Acompanhe cada dedo por `fingerId`. A origem dos pixels fica no canto inferior esquerdo. `Input.multiTouchEnabled = false` limita a leitura ao primeiro contato. O Windows usa pressão binária e a contagem de toques é unitária.
- `Input.ResetInputAxes()` zera as leituras do passo e a suavização. Um botão que continua pressionado volta a alimentar o eixo no passo seguinte. O mesmo texto, clique ou movimento de mouse não é aplicado de novo a cada passo de um lote.
- No multiplayer, `Multiplayer.GetPlayer(i).GetAxis` e `GetAxisRaw` usam o histórico daquele jogador. Texto e amostras completas de dispositivos ficam locais.

## Importar eixos da Unity

No Windows, escolha **Recursos → Importar eixos da Unity** e abra `ProjectSettings/InputManager.asset` em formato de texto. Revise o que será adicionado, substituído ou removido antes de importar. Entradas de mesmo nome viajam juntas. Use **Ctrl+Z** para desfazer a importação. A opção global de teclas físicas da Unity não é transferida.

O arquivo aceita até 1 MiB. O projeto guarda até 256 entradas em `inputAxes`, com nomes de até 64 caracteres. Este fluxo usa o Input Manager clássico. Arquivos `.inputactions` do pacote Input System têm outro formato.

## Compatibilidade e limites

- Os sete comandos de `input` permanecem `left`, `right`, `up`, `down`, `jump`, `use` e `fire`. Seus atalhos originais do controle permanecem ativos. A restauração dos sete padrões mantém as ações adicionais.
- As ações adicionais são botões digitais do projeto. A vírgula separa alternativas. Combinações que exigem teclas simultâneas podem ser testadas em C# com `&&`. `GetAxis` continua oferecendo os eixos de movimento.
- São aceitas até 64 ações adicionais. Cada nome admite até 48 caracteres, começa por letra ou sublinhado e pode conter letras, dígitos, espaços, hífens e sublinhados. Os nomes devem ser únicos mesmo se a diferença for apenas de maiúsculas. Os códigos físicos e os aliases das ações da engine são reservados.
- Use exatamente o mesmo nome no código, inclusive maiúsculas e acentos. Ao renomear ou excluir uma ação, atualize as referências nos scripts e nas regras. Um campo de comandos vazio mantém a ação inativa. Cada campo aceita até 256 caracteres.
- As regras de tecla também consultam as ações por nome. Nos [testes de jogo](Testes-de-jogo-Windows.md), use os códigos físicos para conferir o mapeamento da ação.
- A configuração fica no campo opcional `inputActions` do arquivo `.somnium`. O editor Windows cria o campo ao adicionar a primeira ação. Projetos anteriores continuam funcionando. Tanto o jogador Windows quanto o jogador Web recebem os vínculos configurados.

```json
{
  "inputActions": [
    { "name": "Esquiva", "bindings": "KeyQ,Mouse3,pad:y" }
  ]
}
```

## Testes locais

Com o runtime C# e o núcleo compilados, execute `node tests/input-actions.mjs` para verificar o esquema, o exemplo deste guia e os eventos no worker Web por meio de um adaptador de mensagens do Node.

No Windows, `node tests/input-actions.mjs --x64 --browser` reproduz os mesmos 27 passos também no serviço nativo e no navegador sem interface, com o worker real da partida. O navegador padrão do teste é o Edge. O roteiro compara leituras em `FixedUpdate`, `Update` e `LateUpdate`. Use `node tests/windows-settings.mjs` para verificar a edição do projeto, os cinco botões de mouse e as máscaras XInput. Os testes usam entradas sintéticas e não leem os dispositivos físicos.
