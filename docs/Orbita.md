# Órbita Zero em C#

No Hub, abra **Modelos**, escolha **Órbita Zero** e confirme o nome do projeto. Sua cópia traz duas cenas, dois prefabs e cinco arquivos C# editáveis. Pressione **F5** para jogar a cena aberta. A primeira compilação pode levar alguns segundos.

## Proteja o Setor 7

Clique em **Iniciar missão** ou pressione **Enter**. Mova a nave com **A** e **D** ou com as setas horizontais. Segure **Espaço** ou **F** para disparar. Intercepte seis sondas antes de perder os três pontos de escudo.

A primeira sonda surge no centro. Acerte-a e siga para a esquerda. A próxima vem pela direita. Tanto o choque com a nave quanto a passagem de uma sonda pelo limite inferior custam um ponto de escudo.

Ao terminar, pressione **R** para recomeçar. O recorde fica no armazenamento local do navegador ou do aplicativo. Cada projeto tem seu próprio recorde. As partidas de teste no editor e as do jogo exportado são registradas separadamente.

## Acompanhe uma partida no código

Abra a aba **C#** e use **Arquivo C#** para trocar de script. Os scripts dos prefabs também estão nessa lista.

| Arquivo | Onde atua | O que observar |
| --- | --- | --- |
| `Entrada.cs` | Botão **Começar** em **Entrada** | `Awake` restaura o recorde. `OnClick` e a tecla Enter levam à cena definida em `destino`. |
| `Piloto.cs` | Nave **Piloto** em **Setor 7** | `Update` cria um pulso à frente da nave. `LateUpdate` limita a posição horizontal após o movimento. |
| `Ondas.cs` | Objeto **Ondas** em **Setor 7** | `Update` percorre o vetor `faixas` e cria sondas. Depois dos contatos, `LateUpdate` confere a pontuação e declara a vitória. |
| `Pulso.cs` | Prefab **Pulso** | Cada disparo calcula em `Start` quando deve desaparecer. O tempo de vida padrão é de 1,1 segundo. |
| `Sonda.cs` | Prefab **Sonda** | `OnTriggerEnter` distingue a nave do projétil. `Update` detecta a saída pelo limite inferior. |

Na cena **Entrada**, o campo `{best}` exibe o valor salvo com `Game.Save("best", pontos)`. Na cena **Setor 7**, `{score}` e `{health}` mostram pontos e escudo. As duas cenas leem a mesma meta em `Ondas.Meta`. Assim você pode abrir **Setor 7** e testar a fase diretamente com **F5**.

## Entenda os contatos

O colisor da nave usa a camada 1. O pulso usa a camada 2. Ambos têm máscara 4 e detectam apenas as sondas. A sonda usa a camada 4 e a máscara 3, que combina as camadas 1 e 2. Por isso o disparo pode nascer junto à nave sem atingi-la.

Quando há contato, `Sonda.cs` verifica a tag do outro objeto. Com `disparo`, remove o pulso, toca o som, soma um ponto e salva o recorde se ele aumentou. Com `player`, reduz o escudo. Nos dois casos, a sonda desaparece.

## Mude o ritmo e a meta

1. Pare o jogo com **F5** e abra **Setor 7**. Na hierarquia, selecione **Ondas**. No Inspetor, reduza **Intervalo** de 1,25 para 0,95 segundo. Jogue novamente e observe o tempo para cruzar a tela entre duas sondas.
2. Pare o jogo, selecione **Piloto** e aumente **Recarga** de 0,22 para 0,45 segundo. Mantenha **Espaço** pressionado e compare a distância entre os disparos.
3. Na aba **C#**, abra `Ondas.cs`. Na linha `public const int Meta = 6;`, troque `6` por `3`. Use **Ctrl + Enter** para compilar. Volte à cena **Entrada** e pressione **F5**. A missão agora pede três sondas, o placar começa em **0 / 3** e o terceiro acerto encerra a partida.

Para criar um percurso próprio, altere os números de `faixas` em `Ondas.cs`. Zero representa o centro, valores negativos ficam à esquerda e positivos à direita. Mantenha as posições entre os limites da nave, por padrão −7,7 e 7,7. No código C#, escreva decimais com ponto, como `2.5f`.

## Arquivos e verificação

O arquivo `editor/orbit.ts` monta as cenas e os prefabs a partir dos componentes de `art/orbit/`. A cópia `.somnium` preserva os fontes editáveis do projeto. O HTML exportado leva o código compilado e o ambiente .NET para jogar offline.

Para verificar o modelo no repositório com as dependências instaladas, execute `npm run build` e depois `node tests/orbit.mjs`. O teste abre o HTML offline, verifica as cinco classes compiladas, inicia a missão pelo botão, dispara e confere o recorde após recarregar. Uma segunda partida usa Enter e as teclas de movimento para vencer com o escudo intacto. Depois do reinício, o teste deixa as sondas passar e confirma a derrota.
