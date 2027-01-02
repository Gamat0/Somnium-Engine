# O que a Somnium 0.19.0 beta oferece no Windows

A Somnium é uma engine independente para jogos 2D e 3D. Abre, edita, testa e exporta projetos na máquina do autor, sem conta, mensalidade ou royalties da Somnium. O código, os exemplos e os ícones originais estão sob licença MIT. Preserve os avisos de autoria, confira os termos das dependências e escolha licenças apropriadas para os recursos que adicionar.

## Para quem já usa Unity

| Tarefa | Na Somnium |
| --- | --- |
| Começar uma cena | Hub → Novo projeto → Básicos, Exemplos ou Estudos |
| Reaproveitar comandos do teclado | Editar → [Atalhos de teclado](Atalhos-Windows.md) → Unity (Windows) → Aplicar |
| Ver de onde vieram as configurações gráficas | Recursos → Importar da Unity → [Comparar qualidade da origem](Pipeline-da-Unity-Windows.md) |
| Iluminar sprites em conjunto | GameObject → [Luz global 2D](Luz-2D-Windows.md) e Receber luz 2D no sprite |
| Iluminar parte do sprite | GameObject → [Luz local 2D](Luz-local-Inspector.md). Até oito fontes locais por camada, em ordem de cena, sem sombras 2D |
| Encaixar objetos | Cena → [Grade e encaixe](Grade-Windows.md). Vértices de caixas, planos e cristais |
| Trabalhar em vários projetos | Selecione cada projeto no [Hub](Hub-Windows.md) ou use Ctrl + O no editor. Cada projeto abre em uma janela própria. |
| Gerenciar projetos | Ordenação, pesquisa, etiquetas, favoritos, duplicação, remoção da lista e lixeira local com restauração |
| Buscar no editor | [Ctrl+K](Busca-e-paineis-Windows.md) para encontrar objetos, comandos, componentes e recursos, com prévia e localização |
| Organizar o editor | [Layouts e painéis](Busca-e-paineis-Windows.md) com prévia, escolha da disposição inicial e ampliação por duplo clique |
| Comparar enquadramentos | [Favoritos de câmera](Navegacao-Windows.md), [vista 2D](Vista-2D-Windows.md) e [proporções personalizadas](Vista-Jogo-Windows.md) |
| Localizar recursos | [Painel Projeto](Painel-Projeto-Windows.md) com grade, lista, atalhos e filtros por tipo |
| Organizar objetos | [Hierarquia](Hierarquia-Windows.md) com conjuntos de seleção, renomeação em lote, pai padrão, reordenação e isolamento |
| Adicionar componentes | [Busca por categoria, termo em português ou nome da API](Componentes-Windows.md) |
| Trazer cenas ou pacotes .unitypackage | Recursos → [Importar da Unity](Importar-da-Unity-Windows.md) |
| Explorar e editar | Hierarquia, Cena, Jogo, Projeto, Console e Inspetor. Use F para enquadrar e W, E, R para transformar |
| Separar o que cada câmera vê | Janela → Camadas de renderização |
| Combinar cenários | Cena → Compor cenas. Veja o [Bosque das Lanternas](Cenas-aditivas-Windows.md) e use SceneManager no C# |
| Reutilizar objetos | Prefabs, variantes, atualização das instâncias e edição isolada |
| Produzir um cenário | Terreno, mapa de blocos, sprites, modelagem, curvas e importação de recursos |
| Animar | Clipes, controlador de estados, transições, [clipes de FBX e GLB](FBX-Windows.md) e direção de cena em várias trilhas |
| Iluminar | [Skybox e sol direcional](Skybox-Windows.md), materiais, Shader Graph compatível, câmeras, FXAA, luzes, sombras e [volumes em C#](Volumes-CSharp.md) |
| Simular | Corpos, colisores, gatilhos, vínculos de distância, corda e mola, consultas e navegação |
| Programar | Regras, lógica visual, scripts C#, Monitor C# e extensões de autoria |
| Ajustar um jogo | Canvas, mixer, localização, ações de entrada e ajustes do projeto |
| Medir e testar | Console, Profiler, depurador de quadro, gravação e repetição de partidas |
| Jogar em rede | [Multiplayer](Multiplayer-Windows.md) com F6 no editor e no Player Windows. Cooperação local e por convite para 2 a 4 pessoas |
| Enviar sinais e reaproveitar objetos | [Eventos, mensagens e pools em C#](Eventos-e-reuso-Windows.md) com dois exemplos de iluminação |
| Testar scripts existentes | [Adaptação de C#](API-Unity-Windows.md), referências locais, componentes, câmera e cenas por índice |
| Comparar contatos | [Laboratório de impactos](Fisica-Avancada-Windows.md), cápsulas 2D e 3D, CCD e materiais de contato |
| Converter aparência | [Laboratório de luz](Pipelines-Unity-Windows.md), seis tipos de material e perfis de volume |
| Compor câmeras | [Base e até oito sobreposições](Pilha-de-cameras.md), profundidade por camada e [quatro passes de tela](Passes-de-tela.md) antes da interface |
| Importar grafos | [Subgrafos e URP Fullscreen](Subgrafos-Unity.md) com operações reconhecidas e sem funções HLSL externas |
| Trabalhar em equipe | Projetos em pasta para Git, arquivos .somnium, pacotes .somniumpack e modelos no Hub |
| Distribuir | Windows x64 em pasta ou ZIP, HTML para WebGL 2 e projeto editável |

## Como trazer um projeto

1. Separe os arquivos de mídia que você pode redistribuir. Prefira GLB com dados incorporados. Para glTF local, mantenha os arquivos externos com seus caminhos relativos. Verifique a escala, os materiais, os clipes e a orientação dos eixos após a importação.
2. Selecione um lote pequeno de cenas, prefabs, materiais, recursos e componentes pelo comando Importar da Unity. Confira os avisos, os vínculos, os colisores e o enquadramento.
3. Revise os comportamentos convertidos com `using Somnium` e `SomniumBehaviour`. Comece pelos campos públicos e compare entrada, tempo e movimentos. Use F5 para testar e o Monitor C# para inspecionar um passo.
4. Confira a cena exportada nos destinos desejados. Os renderizadores, as fontes e o áudio podem produzir diferenças visuais e sonoras entre Windows e Web.

## Onde a experiência muda

- Uma cena em branco começa com [gravidade](Contatos-e-Gravidade.md) de −9,81 m/s² em Y. Edite os eixos em **Física e navegação**. A frequência de simulação é de 60 Hz. O limite 2D é uma distância por passo. O repouso automático cobre apenas corpos isolados e totalmente parados.
- Câmeras identificadas na [importação](Pipeline-da-Unity-Windows.md) podem usar um perfil de iluminação e gradação. A aparência de superfícies brilhantes e bordas depende da amostragem, do formato da imagem e do adaptador.

- O conversor lê [pacotes .unitypackage](Pacote-Unity-Windows.md), arquivos .unity, .prefab, .mat e perfis .asset em texto e adapta scripts C# compatíveis. Cenas e prefabs serializados em formato binário ficam de fora. Os scripts usam a API da Somnium. A engine não executa as bibliotecas UnityEngine ou UnityEditor.
- O grafo de materiais e os volumes têm opções próprias. É possível converter materiais e volumes compatíveis de Built-in, URP e HDRP para dados da Somnium. A conversão não executa pipelines, pacotes ou passes personalizados da Unity. A iluminação local no Windows aceita até 256 fontes. Além do sol, até dois holofotes e uma luz pontual por câmera podem [projetar sombras](Sombras-locais-D3D12.md). Não há um sistema completo de iluminação global pré-calculada.
- Os importadores cobrem GLB, glTF, OBJ e [FBX](FBX-Windows.md). Para preservar morph targets use GLB. A reprodução de esqueletos depende dos dados aceitos pelo importador. A edição de rig humanoide e a transferência de movimentos entre esqueletos ficam fora desta versão.
- A física resolve caixas, círculos, esferas e cápsulas com torque de impacto e atrito. A colisão contínua acompanha o deslocamento e o giro contra primitivas, a superfície superior do [terreno](Fisica-Avancada-Windows.md#alcance-e-limites) e [malhas estáticas 3D](Malhas-de-Colisao-Windows.md), inclusive côncavas. As [dobradiças](Dobradicas.md) têm motor e limites de giro. Malhas dinâmicas, contato entre duas malhas, tecido, veículos especializados e fluidos ficam fora desta versão.
- O Monitor C# permite inspecionar e avançar a simulação. A depuração por linha e pilha de chamadas de uma IDE completa é outro fluxo. A gravação de controles reproduz entradas da simulação e não substitui um teste com o dispositivo físico.
- A rede usa IPv4 local entre cópias do mesmo jogo, com o anfitrião no controle da simulação. O HTML de Faróis do Céu oferece teclado dividido. Os serviços de internet, servidores dedicados e protocolos do Unity Netcode ficam fora desta versão.
- A edição é orientada a teclado e mouse. A distribuição nativa cobre Windows x64. O destino Web exige WebGL 2. Não há exportação nativa para macOS, Linux, Android, iOS, consoles ou XR, loja de recursos integrada ou colaboração simultânea em nuvem.

## Código e dependências

O núcleo C++20 executa em x64 no Windows e em WebAssembly na Web. A janela, os painéis e as ferramentas nativas são C#. O renderizador Windows usa Direct3D 12 com HLSL. A integração com os documentos e eventos do jogo ainda usa TypeScript em um processo Node.js local. O ambiente de scripts C# usa .NET em WebAssembly. O editor Web continua disponível em React e TypeScript.

O código da Somnium pode ser compilado e alterado. Windows, Direct3D e os drivers do sistema têm licenças próprias. A distribuição inclui avisos das dependências. Abra os capítulos de arquitetura, compilação e contribuição para estudar ou substituir uma parte da engine.
