# Importar cenas, prefabs e scripts da Unity

O conversor de texto cria cópias editáveis dentro de um projeto Somnium. A leitura é local. Use seus próprios arquivos de criação ou recursos com permissão para conversão. A Somnium pode ler os formatos descritos aqui sem instalar outro editor.

## Experimente com o material incluído

Abra **Tutoriais > Abrir projeto / Observatório e Vagalumes**. Na cena Observatório, procure **Marco 4**, uma das sete instâncias do prefab Farol. Em **Planeta**, inspecione a referência a **Praça** e o campo de velocidade do componente C#. Pressione F5 para executar e F5 novamente para voltar. No menu Cena, abra **Vagalumes** e observe os nove objetos com o mesmo sprite. O do centro usa um corpo dinâmico e o segundo script convertido. Pressione F5 e use A ou D e Espaço para reunir as oito luzes. O script `Vagalume.cs` usa [impulsos, sensores e cor do sprite](Corpos-CSharp-Windows.md).

## Traga seus arquivos

1. Abra ou crie um projeto de destino na Somnium. Escolha **Recursos > Importar da Unity**. O comando também está no menu Cena e na busca Ctrl + K.
2. Selecione um [pacote .unitypackage](Pacote-Unity-Windows.md) ou arquivos de texto `.unity`, `.prefab`, `.mat`, `.asset`, `.physicsMaterial`, `.physicMaterial`, `.physicsMaterial2D`, `.shadergraph` ou `.cs`. Para objetos que usam referências externas, inclua os arquivos referenciados. Mantenha os arquivos `.meta` ao lado de cada original. O leitor os associa pelo nome completo e consulta o GUID sem procurar por outras pastas no computador.
3. Use **Adicionar arquivos** para completar o lote com recursos de outros diretórios. Inclua imagens PNG, JPEG ou WebP e modelos GLB, OBJ ou [FBX](FBX-Windows.md). Arquivos WAV PCM também entram como recursos avulsos. Escolha os próprios arquivos de mídia. Os `.meta` são lidos automaticamente.
4. Alterne entre cenas, prefabs, materiais e código na lista. A prévia 3D usa Direct3D 12. A prévia de código mostra a versão traduzida e compilada, sem ativar construtores nem eventos de jogo. Confira o relatório antes de prosseguir.
5. Marque **Definir a cena como inicial** para trocar a entrada do jogo. Se estiver em outro recurso, vale a primeira cena da lista. Clique em **Importar tudo** e use Ctrl + Z para desfazer o lote. Salve com Ctrl + S quando quiser gravar o destino. A operação mantém os arquivos de origem intactos.

## Abrir os mesmos arquivos novamente

Quando o projeto reconhece um lote idêntico, a prévia exibe **Lote já importado** e mostra o conteúdo atual do projeto. Selecione uma entrada e clique em **Localizar** para encontrá-la no painel Projeto. As mudanças locais e o histórico de desfazer permanecem intactos. Para adicionar outra cópia de cenas, prefabs ou materiais, use **Importar cópia…** e confirme na prévia seguinte. A cópia pode reutilizar scripts locais do mesmo lote quando o nome continua único, o GUID está disponível e a compilação é válida. Os campos de objeto apontam para os itens da nova cena.

A ordem dos arquivos pode mudar. Nos lotes novos, renomear uma cena ou um prefab com GUID preservado e conteúdo idêntico mantém o vínculo. Para registros de versões anteriores, o nome original ainda pode ser necessário. Se o conteúdo ou o GUID mudar, confira a nova conversão antes de importá-la. A Somnium não mescla as edições dos dois projetos. Guarda no projeto o resumo e os identificadores dos últimos 64 lotes. O registro fica fora do jogo exportado. Se um item foi excluído, a janela avisa antes de oferecer **Criar cópia**.

Se a origem contém uma pasta `ProjectSettings`, veja [como conferir o pipeline e os níveis de qualidade](Pipeline-da-Unity-Windows.md) na prévia. A escolha explica as configurações da origem e não troca o renderizador da Somnium.

Um arquivo alterado ou um conjunto diferente abre uma nova conversão. A Somnium não mescla alterações recebidas da Unity com edições locais. Projetos importados em versões anteriores só passam a reconhecer um lote a partir da primeira importação registrada.

## O que o leitor recupera

| Conteúdo | Conversão |
| --- | --- |
| GameObject e Transform | Hierarquia, nomes, estado ativo, etiqueta, escala e transformação local. A passagem de coordenadas espelha Z e converte o quaternion antes de calcular os ângulos do Inspetor. |
| Prefabs | Arquivo independente e instâncias por GUID. Mantém as substituições simples de nome, posição, escala, rotação, atividade e primeiro material. Prefabs aninhados são incorporados à hierarquia. |
| Malhas | Cubo, esfera, cilindro, cápsula, plano e quadrilátero. Geometrias de escala diferente podem virar filhos visuais. GLB, OBJ e FBX externos são vinculados como modelos completos. |
| Materiais | Seis famílias de materiais de Built-in, URP e HDRP, recorte, descarte de faces, emissão e mapas de base, normal e canais de superfície. Veja [dados convertidos e limites](Pipelines-Unity-Windows.md). |
| Volumes | Perfis em .asset ligados à cena, com ajustes seletivos de cor, balanço de branco, bloom, vinheta e mapeamento de tons. |
| Câmera e iluminação | Perspectiva, tamanho ortográfico, máscara de 16 camadas, cor de fundo sólida, ambiente, névoa e luzes direcional, pontual e de foco. O campo `m_Sun` identifica a direcional. Quando a câmera usa um material de céu, a Somnium o aproxima pelo [Skybox procedural](Skybox-Windows.md) e informa a substituição. Uma cena sem câmera ativa recebe uma câmera de apoio. |
| Física | BoxCollider, SphereCollider, CapsuleCollider, BoxCollider2D, CircleCollider2D, CapsuleCollider2D, colisão contínua linear e angular, sensores, massa, gravidade, amortecimento linear e angular, travas de posição e rotação e interpolação de corpos na raiz. Em 2D, recupera também simulação, massa automática e densidade. Em 3D, preserva centro de massa e tensor de inércia manuais, com conversão dos eixos. Consulte [Girar com torque](Fisica-Avancada-Windows.md) para testar o resultado. Caixas e cápsulas mantêm a orientação do objeto e o centro local. Confira as dimensões de projetos antigos importados com uma caixa envolvente. |
| Sprites | SpriteRenderer simples, imagem, cor, alfa, inversão e pixels por unidade. O modelo URP 2D com `Light2D` ativa é reconhecido mesmo sem sprites. As [luzes 2D](Luz-2D-Windows.md) globais e locais preservam cor, intensidade, estado e camadas de ordenação com o estilo 0. Revise pivô, ordenação e recortes de atlas. |
| Eventos | Recupera chamadas persistentes de `UnityEvent` em scripts compatíveis e de `Button.onClick` da UGUI, inclusive entre instâncias. Preserva a ordem, o componente de destino, a função, o estado e os argumentos. Veja [Eventos no Inspetor](Eventos-no-Inspetor-Windows.md). |
| C# | O Roslyn adapta nomes de tipos e namespaces básicos, como `UnityEngine` e `MonoBehaviour`, para a API da Somnium. As fontes são recompiladas junto com o projeto. O Inspetor recupera valores simples, vetores, cores e referências locais a GameObjects, Transform e componentes. Veja a [API e seus limites](API-Unity-Windows.md). |

Uma fonte que falhar na compilação aparece no relatório e fica de fora. As demais passam por nova compilação. Arquivos de código existentes com o mesmo nome são preservados. Para um componente ausente, corrija a cópia do script, importe-o e anexe-o no Inspetor. Leia [Scripts em C#](CSharp.md) e [Monitor C#](Monitor-CSharp-Windows.md). Mesmo quando compila, o código pode exigir revisão de eixos, entrada, tempos e nomes de objetos.

## Importar a gravidade da cena

Escolha o arquivo `.unity` dentro de **Assets** no projeto local. O leitor procura `DynamicsManager.asset` ou `Physics2DSettings.asset` em **ProjectSettings**. Em 3D, ele inverte o sinal de Z como faz com as posições. Em 2D, importa X e Y e, quando há um valor válido, a [distância máxima por passo](Forcas-Acumuladas.md#limitar-a-distância-por-passo).

Uma cena avulsa sem origem confirmada recebe gravidade Y de −9,81 m/s² e um aviso. O importador não herda eixos nem limites da cena usada como modelo. Verifique os avisos sobre intervalo e modo de simulação. A Somnium usa 60 passos por segundo. Com um intervalo de origem diferente, confira a posição dos corpos e a duração dos movimentos em jogo.

## Conferir a física de uma cena importada

Em **Física e navegação**, selecione o corpo e confira o contorno antes de iniciar a simulação. Uma cena usa uma dimensão física. Se o lote combinar corpos 2D e 3D na mesma cena, a Somnium usa o modo 3D e avisa que excluiu as dobradiças 2D. Importe cenas separadas para manter as duas simulações independentes.

- **Materiais físicos** — Selecione o material e o arquivo de cena ou prefab no mesmo lote. A Somnium procura o GUID e o identificador interno do material e copia os coeficientes e as regras de combinação para cada colisor. Em 3D, preserva os atritos estático e dinâmico. Em 2D, o material do corpo vale quando o colisor não tem material próprio. A média geométrica de 0,25 e 0,64 resulta em 0,40. Alterar uma cópia na Somnium afeta apenas aquele colisor.
- **Dobradiças** — A aba **Juntas** mostra o pivô, o alvo, os batentes e o motor de `HingeJoint` ou `HingeJoint2D`. O dono deve ter corpo dinâmico e colisor na raiz. A âncora automática é recalculada no espaço do alvo usando a pose importada, inclusive a escala e a rotação. As juntas 3D mantêm a mola, o amortecimento, o alvo angular e a opção de aceleração. Se motor e mola estiverem ativos, o motor prevalece. A junta 2D pode liberar a translação com `useConnectedAnchor` desativado. Uma referência explícita ao corpo que não puder ser resolvida gera um aviso e deixa a junta de fora. Revise [as opções e os limites da dobradiça](Dobradicas.md).
- **Malhas estáticas** — Um `MeshCollider` 3D sem `Rigidbody` e sem a opção `Convex` pode usar uma forma interna reconhecida ou um modelo externo. Inclua o modelo e o arquivo `.meta` correspondente. O leitor usa o modelo inteiro na pose inicial. Revise a escala e as submalhas se o original usava só uma peça. A geometria fica salva no colisor, e as aberturas permanecem livres nas [consultas](Consultas-de-malha.md). Para atualizar os triângulos após mudar o visual, consulte [Editar colisores de malha](Editar-Colisores-de-Malha-Windows.md).

A importação mantém um colisor e uma junta por corpo. Volumes em filhos, malhas convexas geradas automaticamente, articulações, ruptura por força ou torque e batentes com restituição específica exigem revisão manual.

## Conferir as sombras

Nas fontes de luz 3D, verifique **Sombras**, **Bordas rígidas** e **Força da sombra**. O importador também distingue os modos de projeção da malha, incluindo **Duas faces** e **Somente sombra**. Neste último modo a malha desaparece da câmera e pode continuar sombreando o cenário. Os limites de fontes simultâneas estão no [guia de sombras locais](Sombras-locais-D3D12.md).

## Conferir a luz de um sprite

1. Importe a cena e a textura com os respectivos arquivos `.meta`. Inclua também o `.mat` se ele apontar para o shader Sprite-Lit-Default. Sprites com Sprite-Unlit-Default ou material desconhecido permanecem sem iluminação 2D.
2. Na vista Jogo, confira se a luz e seus pais estão ativos e se o ID de ordenação do sprite pertence às camadas da luz. Uma lista vazia deixa todas as camadas de fora. Se o campo estiver ausente, a luz alcança todas. Cada lista admite até 256 IDs de 32 bits.
3. Para uma luz **Spot** do URP, confira os raios interno e externo, a abertura do cone e a queda de intensidade. A Unity grava a luz circular e o cone como `Point` (`m_LightType: 3`). O cone acompanha o eixo Y positivo local. Uma abertura externa de 360° forma um círculo e 0° apaga a contribuição. A Somnium limita os valores internos aos externos e aproxima a curva de queda.

O estilo 0 pressupõe multiplicação sem máscara. A Somnium soma as contribuições e considera até oito luzes locais relevantes por camada na ordem da cena. Luzes globais não consomem essas vagas. O relatório aponta conflitos entre globais e efeitos que pedem revisão, como ordem personalizada, mistura alfa, texturas de projeção, volumes, sombras e mapas de normais. Luzes Freeform, Sprite, Parametric, Provider e outros estilos de mistura ficam fora da conversão.

## Conferir os eventos de uma cena ou prefab

1. Salve a cena e os prefabs em texto na Unity. Inclua no mesmo lote as cenas, os prefabs usados e os scripts de origem e destino. Preserve os `.meta` ou exporte um `.unitypackage` com as dependências.
2. Na prévia, selecione uma cena ou prefab e clique em **Ver vínculos**. O número indica quantas chamadas foram recuperadas nesse item. A lista mostra até 256 chamadas. Confira o emissor, o receptor, a função e o argumento. Os números ao lado do nome de um script distinguem componentes repetidos no mesmo objeto. Use **Ver cena** ou **Ver prefab** para voltar.
3. Confira os avisos, importe e salve. Se já importou o mesmo lote com uma versão anterior, use **Importar cópia…** para refazer a conversão sem substituir edições locais. No [Inspetor](Eventos-no-Inspetor-Windows.md), abra o objeto que dispara o evento e teste as chamadas com F5.

A Somnium associa os identificadores de cada arquivo aos objetos de cada instância. Duas cópias podem ter destinos diferentes, mesmo com nomes idênticos. As substituições da instância podem mudar o tamanho da lista, o destino, a função, o estado e os argumentos. Uma lista esvaziada fica vazia apenas nessa cópia. Um script acrescentado à instância pode receber ou disparar eventos.

São aceitos parâmetros dinâmicos, funções sem argumentos e valores fixos `int`, `float`, `string`, `bool` e `GameObject`. Chamadas desligadas continuam na lista. O importador mantém os estados de execução e não executa as funções durante a prévia.

Um botão UGUI recebe o evento **Ao Clicar** do script editável `EventoDeClique.cs`. Botões diferentes podem compartilhar o script e manter listas independentes. Confira a posição aproximada, as cores e o texto, que parte do nome do objeto. Outros controles nativos e a composição completa do Canvas exigem adaptação.

O relatório avisa quando o destino ou o método não puder ser ligado. Referências a recursos externos sem objeto equivalente, métodos incompatíveis e componentes ausentes ficam de fora. Chamadas adicionadas só durante a execução não estão serializadas na cena. Cada campo aceita 256 chamadas, cada documento até 16.384 e o lote até 65.536 ao expandir os prefabs.

## Limites de leitura

O leitor aceita até 128 arquivos por lote, 32 MiB por arquivo e 64 MiB ao todo. A gravação do projeto tem limite de 96 MiB. A identificação de recursos usa arquivos `.meta` em texto de até 256 KiB. Uma cena admite até 8.192 objetos e um prefab até 4.096. O leitor cria IDs locais novos e mantém apenas a parte dos dados que consegue representar.

O conversor cobre um subconjunto do formato em texto. Cenas, prefabs e materiais serializados em formato binário, shaders personalizados, dependências de pacotes de terceiros, rigs humanoides, alterações complexas de instâncias e APIs completas de UnityEngine ou UnityEditor ficam fora desse fluxo. Uma prévia com aparência correta não assegura comportamento igual ao do projeto original. Teste a câmera, as colisões e as interações no Player.

## Conferir a importação

O exemplo **Observatório e Vagalumes** está em `art/observatory.json`. Para verificar o leitor de pacotes com arquivos de teste gerados localmente, siga o [teste de pacotes no Windows](Pacote-Unity-Windows.md#teste-local). A compilação e esses testes dispensam a instalação da Unity.

A implementação considera o [formato de serialização em texto](https://docs.unity3d.com/6000.0/Documentation/Manual/FormatDescription.html), a [referência de classes](https://docs.unity3d.com/6000.0/Documentation/Manual/ClassIDReference.html), a [orientação dos eixos](https://docs.unity3d.com/6000.0/Documentation/Manual/QuaternionAndEulerRotationsInUnity.html) e os [argumentos do editor](https://docs.unity3d.com/6000.0/Documentation/Manual/EditorCommandLineArguments.html). Os identificadores de primitivas foram conferidos com o [mapeamento do modelconv](https://pkg.go.dev/github.com/binzume/modelconv/unity) e os arquivos de teste locais.
