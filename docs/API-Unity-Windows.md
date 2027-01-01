# Scripts C# com a API Unity no Windows

Crie um script `Disparador.cs` na Somnium e cole o código abaixo. O compilador Roslyn identifica `UnityEngine` e `MonoBehaviour`, adapta o código em memória e gera o assembly do jogo. Ao converter arquivos Unity pelo importador, a versão adaptada fica gravada no projeto. Use o arquivo `.meta` correspondente para localizar o componente nas cenas.

```csharp
using UnityEngine;
using UnityEngine.SceneManagement;

public class Disparador : MonoBehaviour
{
    [SerializeField] Transform saida;
    [SerializeField] GameObject modelo;
    [Min(0.05f)] public float duracao = 2f;

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.Space) && saida && modelo)
        {
            var tiro = Instantiate(modelo, saida.position, saida.rotation);
            tiro.SetActive(true);
            Destroy(tiro, duracao);
        }
        if (Input.GetKeyDown(KeyCode.R))
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }
}
```

Anexe o script a um objeto ativo. No Inspetor, atribua um objeto de saída e um modelo da cena com malha visível. Deixe o modelo inativo. Durante a partida, **Espaço** cria uma cópia temporária na saída. **R** recarrega a cena. Para um prefab da biblioteca use `Game.Spawn(nome, posicao)`.

## Selecionar um corpo com o mouse

Anexe `Seletor.cs` a um objeto ativo em uma cena 3D com câmera e um objeto com colisor. Clique sobre o objeto e confira o nome no console.

```csharp
using UnityEngine;

public class Seletor : MonoBehaviour
{
    void Update()
    {
        if (!Input.GetMouseButtonDown(0)) return;
        Camera camera = Camera.main;
        if (!camera) return;
        Ray raio = camera.ScreenPointToRay(Input.mousePosition);
        if (Physics.Raycast(raio, out var contato, 100f))
            Debug.Log(contato.transform.name);
    }
}
```

A câmera principal usa a primeira câmera ativa com a tag `MainCamera` ou a câmera ativa selecionada na cena. Nas fontes Unity o compilador converte o ponteiro para os pixels lógicos de `Screen.width` e `Screen.height`, com origem no canto inferior esquerdo. Scripts Somnium podem usar `Input.mouseScreenPosition`. O espaço de viewport vai de 0 a 1. A coordenada Z representa a distância assinada ao longo do eixo da câmera.

As conversões entre mundo, tela e viewport usam a lente, a posição e a orientação mundial da câmera. `fieldOfView` aceita 5 a 165 graus, `orthographicSize` mede a metade da altura visível e `cullingMask` usa as 16 camadas do projeto. Use `nearClipPlane` e `farClipPlane` para alterar os planos de corte. Em cenas antigas, os valores iniciais são 0,01 e 5.000. Uma alteração de lente reenvia a cena aos renderizadores. Evite variar a lente a cada quadro em cenas grandes.

## Câmeras e iluminação

- `Camera.allCameras`, `allCamerasCount` e `GetAllCameras` enumeram as câmeras habilitadas em objetos ativos. A Somnium desenha a Base selecionada e as entradas ativas da sua [pilha](Pilha-de-cameras.md). `CalculateFrustumCorners` usa a visão monocular. `GeometryUtility.CalculateFrustumPlanes` e `TestPlanesAABB` testam uma caixa no espaço do mundo.
- Use a [matriz de visibilidade](Matrizes-Camera.md) para testar uma caixa ou peça os planos diretamente à câmera. A Somnium usa −Z à frente da câmera e profundidade normalizada de 0 a 1. A prova compara as distâncias entre planos e projeções normalizadas.
- `UniversalAdditionalCameraData.cameraStack` oferece uma lista ordenada de câmeras na Base. Configure `renderType` e `clearDepth` e use `Camera.enabled` para suspender uma lente sem desativar o objeto. A Somnium valida a lista no fim do ciclo de scripts ou antes de instanciar uma cópia. Um lote inválido restaura a lista anterior com aviso no Console.
- `Camera.GetScreenPass` e `MoveScreenPass` são extensões da Somnium para [passes de tela](Passes-de-tela.md). A força do passe não muda o material da biblioteca.
- `camera.GetUniversalAdditionalCameraData()` acessa ou cria os dados de URP. Defina `renderPostProcessing`, `renderShadows`, `volumeLayerMask`, `volumeTrigger` e `antialiasing`. Em HDRP use `GetComponent<HDAdditionalCameraData>()`, `volumeAnchorOverride`, `volumeLayerMask` e `antialiasing`. Para suavização, escolha `AntialiasingMode.FastApproximateAntialiasing` na URP e o enum aninhado em `HDAdditionalCameraData` no HDRP. `None` desativa o filtro.
- `GameObject.layer` e `LayerMask` trabalham com as 16 camadas de desenho do projeto. A máscara de visibilidade, a dos volumes e os filtros físicos são independentes.
- `RenderSettings` expõe neblina, cor do ambiente, céu, chão e intensidade. Atribua uma luz direcional a `RenderSettings.sun` para orientar o [Skybox](Skybox-Windows.md) ou use `null` para voltar à seleção automática. `Light` expõe ativação, tipo, cor, intensidade, alcance, cone interno, cone externo e sombras. Uma luz direcional fornece o mapa de sombras principal. As sombras suaves são aproximadas.
- O [guia de volumes](Volumes-CSharp.md) mostra como ativar e modificar efeitos durante a partida. No [Laboratório de luz](Pipelines-Unity-Windows.md), abra `Perfis.cs` para acompanhar as teclas C, V e H.

## Editar no Visual Studio ou VS Code

Exporte o projeto C# do Laboratório de luz ou do Laboratório de impactos. No editor web, extraia o ZIP inteiro. Abra `Projeto.csproj` com o SDK .NET 10 instalado e mantenha `Somnium.dll`, `Somnium.Compiler.dll` e `Somnium.json` junto ao projeto.

1. Edite os originais em `Scripts`. Você pode manter `using UnityEngine`, `using UnityEngine.SceneManagement` e a classe base `MonoBehaviour`. O projeto também aceita fontes Somnium na mesma pasta.
2. Na pasta do projeto, execute `dotnet build Projeto.csproj`. O gerador Roslyn adapta o conjunto de fontes e compila as cópias com a API da Somnium. O processo usa o SDK local e dispensa a instalação da Unity.
3. Consulte o resultado em `Gerados/Somnium.Compiler/Somnium.Compiler.WorkspaceGenerator`. Por exemplo, a declaração de `Perfis` passa a herdar de `SomniumBehaviour`. Para atualizar as cópias após novas edições, salve os originais e compile novamente. Uma reconstrução completa usa `dotnet build Projeto.csproj -t:Rebuild`.
4. No Windows, importe a pasta do projeto C# ou a subpasta `Scripts`. No editor web, compacte a pasta `Scripts` em ZIP para atualizar. Confira as mudanças, compile e teste. Manter os nomes preserva os vínculos com as cenas. O importador ignora `Gerados`, os binários e o projeto da IDE.

Para testar a ida e volta, acrescente `public int revisaoExterna = 41;` dentro da classe `Impacto`. Salve, compile, reimporte e selecione uma cápsula no Inspetor. O novo campo aparece na instância que já estava ligada à cena.

Em projetos com fontes Unity, o SDK recebe os originais como arquivos adicionais. A [extensão Somnium para o VS Code](IDE.md#assistência-no-vs-code) analisa os próprios arquivos em `Scripts`, inclusive durante a digitação. Ela converte os nomes em memória e mapeia os diagnósticos para as colunas do texto original. A compilação externa pode indicar colunas diferentes após a adaptação. A validação final acontece no editor da Somnium, pois o SDK local também oferece bibliotecas indisponíveis na VM do jogo.

Projetos que só contêm fontes nativas continuam compilando diretamente os arquivos de `Scripts`. Se você passar a usar fontes Unity num projeto externo antigo, importe os originais na Somnium e exporte uma nova pasta C# para receber o adaptador.

## Percorrer uma grade em C#

Use [RectInt](https://docs.unity.com/en-us/engine/6000.7/script-reference/unityengine/rectint) para uma região 2D e [BoundsInt](https://docs.unity.com/en-us/engine/6000.7/script-reference/unityengine/boundsint) para um volume 3D. Os construtores recebem posição e tamanho. Para definir as duas bordas diretamente, use `SetMinMax`. Os scripts podem manter `using UnityEngine;` ao entrar pelo compilador ou pelo importador.

```csharp
using UnityEngine;

public class GradeDaSala : MonoBehaviour
{
    void Start()
    {
        var sala = new RectInt(-1, 2, 3, 2);
        if (!sala.Contains(new Vector2Int(-1, 2)) || sala.Contains(new Vector2Int(2, 2))) return;
        var pilha = new BoundsInt(sala.x, sala.y, 0, sala.width, sala.height, 2);
        int total = 0, ocupadas = 0;
        foreach (Vector3Int celula in pilha.allPositionsWithin)
        {
            total++;
            if (celula.x == 0) ocupadas++;
        }
        Debug.Log($"Grade da sala com {ocupadas} de {total} células ocupadas.");
    }
}
```

Anexe `GradeDaSala.cs` a um objeto e pressione F5. O Console deve mostrar 4 de 12 células ocupadas. O mínimo de cada eixo está incluído e o máximo fica de fora. A iteração percorre X primeiro, depois Y e por último Z. Uma dimensão zero produz uma sequência vazia. Tamanhos negativos conservam o sinal em `size` e a origem em `position`. Consulte `min` e `max` para obter os limites ordenados.

`ClampToBounds` ajusta primeiro a posição e encurta o tamanho que ultrapassa a borda superior. Em 2D, `Overlaps` usa comparações estritas entre bordas. Dois retângulos que apenas se tocam ficam separados. Se você precisa garantir uma célula em comum, descarte antes os retângulos com largura ou altura zero.

## Alterar uma superfície no C#

O [guia de cores](Cores-API.md) apresenta a paleta de 157 nomes, a interpolação de `Color32`, as conversões HSV e a relação entre RGB linear e sRGB.

O **Laboratório de luz** usa a tecla **M** para alterar o acabamento da esfera URP-Lit. Pressione novamente para recuperar os valores anteriores. Em `Perfis.cs`, a propriedade `Renderer.material` controla a instância da cena. Outras malhas e o material da biblioteca preservam seus valores. As mudanças aparecem no Direct3D 12 e no Player Web.

```csharp
var superficie = GetComponent<Renderer>().material;
var luz = Shader.PropertyToID("_EmissionColor");
if (superficie.HasProperty(luz))
{
    superficie.SetColor(luz, new Color(.07f, .6f, 2.8f));
    superficie.SetFloat("_Metallic", .1f);
    superficie.SetFloat("_Smoothness", .85f);
}
```

Use `HasProperty`, `HasColor`, `HasVector`, `HasFloat`, `HasTexture` e os pares `GetColor/SetColor`, `GetVector/SetVector` e `GetFloat/SetFloat` com nomes ou IDs. Os IDs são locais à execução.

| Propriedades | Destino da alteração |
| --- | --- |
| `_Color`, `_BaseColor`, `_UnlitColor` | Cor base e opacidade. O modo alfa do material determina como a transparência aparece. |
| `_EmissionColor`, `_EmissiveColor` | Emissão RGB linear, gravada como cor sRGB de 8 bits e multiplicador HDR de até 65.504. O alfa da emissão é ignorado. |
| `_Metallic` | Metal de 0 a 1 |
| `_Glossiness`, `_Smoothness` | Suavidade de 0 a 1, convertida em rugosidade pela diferença para 1 |
| `_OcclusionStrength` | Intensidade da oclusão de 0 a 1 |
| `_BumpScale`, `_NormalScale` | Intensidade do mapa normal de 0 a 4 |
| `_Cutoff`, `_AlphaCutoff`, `_AlphaClipThreshold` | Limiar do recorte alfa de 0 a 1 |
| `_MainTex`, `_BaseMap`, `_BaseColorMap`, `_UnlitColorMap` | Escala e deslocamento do mapa base, compartilhados pelos mapas de superfície |
| `_MainTex_ST`, `_BaseMap_ST`, `_BaseColorMap_ST`, `_UnlitColorMap_ST` | Vetor com escala X, escala Y, deslocamento X e deslocamento Y |

Esses nomes referem-se aos canais suportados pela Somnium. A conversão de cores pode introduzir arredondamento. Um canal pode estar disponível sem produzir efeito visual, por exemplo metal em um material sem iluminação. O adaptador não carrega um shader arbitrário nem interpreta propriedades adicionais de um pacote.

## Destacar um objeto sem mudar o material

Crie `Destaque.cs`, anexe a uma malha simples e pressione **H** durante a partida. O destaque pertence ao objeto selecionado. Uma segunda pressão remove o bloco e revela os valores atuais do material, inclusive os que outro script mudou durante o destaque.

```csharp
using UnityEngine;

public class Destaque : MonoBehaviour
{
    private readonly MaterialPropertyBlock bloco = new MaterialPropertyBlock();
    private Renderer alvo;
    private bool ligado;

    void Start()
    {
        alvo = GetComponent<Renderer>();
        bloco.SetColor("_BaseColor", Color.cyan);
        bloco.SetFloat(Shader.PropertyToID("_Smoothness"), .8f);
    }

    void Update()
    {
        if (!alvo || !Input.GetKeyDown(KeyCode.H)) return;
        ligado = !ligado;
        alvo.SetPropertyBlock(ligado ? bloco : null);
    }
}
```

O [bloco de propriedades](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/MaterialPropertyBlock.html) é copiado no envio. Para editar uma cópia, chame [GetPropertyBlock](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/Renderer.GetPropertyBlock.html), altere os valores e envie novamente com [SetPropertyBlock](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/Renderer.SetPropertyBlock.html). A leitura substitui o conteúdo do destino. Na ausência de dados, `isEmpty` fica verdadeiro. Use `HasPropertyBlock()` para consultar o renderizador. A Somnium aceita um bloco por renderizador e outro para o material de índice 0. O segundo tem prioridade sobre todo o primeiro. Remova o bloco do índice com `SetPropertyBlock(null, 0)` para voltar ao bloco do renderizador.

Use `SetMatrix` e `GetMatrix` para uma matriz. Os pares `SetFloatArray` e `GetFloatArray`, `SetVectorArray` e `GetVectorArray`, `SetMatrixArray` e `GetMatrixArray` trabalham com matrizes de dados ou listas C#. A primeira atribuição define a quantidade de entradas. Se enviar menos valores, as posições finais mantêm os dados anteriores. O excedente de uma lista maior é descartado. Use `Clear()` antes de mudar o tamanho. A leitura simples recupera o primeiro elemento do tipo correspondente.

O bloco guarda cores, vetores, matrizes, números reais e inteiros por nome ou ID. A leitura conserva os valores originais. A imagem usa os canais da tabela e ignora nomes personalizados. Se dois nomes apontarem para o mesmo canal, prevalece o último valor escrito. Modelos importados com materiais internos, listas de submateriais, troca da imagem em tempo de execução e propriedades de shaders arbitrários ficam fora dessa conversão.

Para animar a textura, use `material.mainTextureScale`, `material.mainTextureOffset`, `GetTextureScale`, `SetTextureScale`, `GetTextureOffset` e [SetTextureOffset](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/Material.SetTextureOffset.html). A escala aceita de 0,01 a 256 por eixo. O deslocamento usa a origem inferior esquerda da Unity. Dentro de um bloco, use por exemplo `bloco.SetVector("_BaseMap_ST", new Vector4(2, 3, 0, .25f))`. Folhas de sprites seguem o recorte da animação.

## Comportamento e limites

- **Transformações.** Nos arquivos Unity, o Roslyn resolve os membros de `Transform` para usar posição, quatérnio e direções mundiais. `Translate` e `Rotate` usam o espaço local por padrão. Scripts nativos Somnium conservam a semântica anterior. A frente da Somnium é −Z. Revise os eixos ao portar. `SetParent` recusa ciclos, pais de outra cena e corpos físicos fora da raiz. Escalas negativas ou não uniformes com rotação podem produzir aproximações.
- **Referências.** O Inspetor guarda o ID do objeto. Campos de tipo `Transform`, componente nativo ou script recebem a primeira instância compatível. O carregamento resolve referências cruzadas antes de `Awake`, inclusive para objetos inativos. O importador lê referências locais por fileID e nomes antigos de `FormerlySerializedAs`. Referências externas, listas serializadas e várias instâncias do mesmo tipo exigem revisão.
- **Busca.** `GameObject.Find` nos scripts Unity procura objetos ativos por nome ou caminho. Há consultas por tag, `Camera.main`, `FindFirstObjectByType`, `FindAnyObjectByType`, `FindObjectsByType` e variantes antigas. `GetComponents` aceita interfaces, tipos e listas, inclusive nas buscas de filhos e pais.
- **Criação.** `Instantiate` duplica a hierarquia de um objeto da cena, remapeia campos serializáveis internos e pode devolver o componente clonado. `AddComponent` cria scripts, luz, câmera, renderizador de malha ou sprite, áudio e corpos básicos compatíveis com o modo da cena. A física reúne corpo e forma no mesmo registro. A VM verifica `RequireComponent` e `DisallowMultipleComponent` na entrada de scripts e nas adições dinâmicas. O documento permanece intacto.
- **Ciclo de vida.** `Awake` aguarda a ativação do objeto e também alcança scripts desabilitados. `OnEnable` e `OnDisable` acompanham a atividade do script. A execução regular das novas instâncias começa na sincronização seguinte. `DefaultExecutionOrder` ordena os scripts sincronizados. Desativar um objeto cancela suas corrotinas e chamadas agendadas. Para escolher uma ocorrência específica de um tipo repetido, use `GetComponents<T>()[indice]`. Ao passar essa instância a `Instantiate` ou `Destroy`, a VM distingue as ocorrências.
- **Destruição.** `Destroy` aceita objeto ou script, com atraso opcional em segundos simulados. Um objeto é desativado imediatamente quando o prazo vence e removido na limpeza. A remoção isolada de componente nativo é incompatível.
- **Cenas.** `buildIndex` segue a ordem do projeto a partir de zero. `sceneCount` enumera as carregadas e `sceneCountInBuildSettings` conta todas. Cargas simples e aditivas são aplicadas ao fim do passo.
- **Escopo.** A adaptação de código-fonte faz parte do compilador da Somnium. Um projeto externo criado manualmente que só referencia `Somnium.dll` precisa da versão convertida do script. Pacotes externos, DLLs Unity, `UnityEditor` e módulos ausentes geram diagnósticos.

Os testes em `tests/unity-api.ts` exercitam as duas rotas de compilação e executam os cinco exemplos deste guia. Também cobrem projeção em câmera com pai, contato por raio, duas instâncias da mesma classe, referências cruzadas, cópia em `Awake`, cancelamento de corrotina e troca de cena. A suíte `npm.cmd test` usa os binários gerados por `npm.cmd run managed`.

O teste `tests/ide.ts` cobre o ZIP misto e a atualização seletiva. Com a biblioteca Windows pronta, `node tests/windows-scripts.mjs` exercita os dois laboratórios, a edição de originais, a reimportação e as compilações consecutivas pelo SDK .NET 10.

## Visibilidade e sombras por renderizador

Use `var r = GetComponent<Renderer>();` em um objeto com malha ou sprite. As alterações são locais à instância e funcionam junto com `MaterialPropertyBlock`. Na Web e no Windows, ocultar o desenho preserva scripts, colisores, luzes e objetos filhos ativos.

| Propriedade | Efeito na Somnium |
| --- | --- |
| [enabled](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/Renderer-enabled.html) | `r.enabled = false;` oculta a malha. O estado pode vir salvo no projeto. |
| [forceRenderingOff](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/Renderer-forceRenderingOff.html) | `r.forceRenderingOff = true;` oculta temporariamente o desenho e preserva o valor de `enabled`. Ao remover o bloqueio, a malha continua oculta se estiver desabilitada. |
| [receiveShadows](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/Renderer-receiveShadows.html) | `r.receiveShadows = false;` impede o recebimento de sombras em superfícies iluminadas e preserva a projeção. |
| [shadowCastingMode](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/Rendering.ShadowCastingMode.html) | Use `using UnityEngine.Rendering;` e alterne entre `ShadowCastingMode.On` e `ShadowCastingMode.Off` para projetar ou deixar de projetar sombras. |

Use `ShadowCastingMode.TwoSided` para projetar pelos dois lados da geometria ou `ShadowCastingMode.ShadowsOnly` para manter só a sombra. Desativar o Renderer também desliga a projeção. Em modelos GLB, os controles valem para todas as partes da instância. A troca mantém a animação em curso.

Em uma luz 3D, `light.shadows` aceita `LightShadows.None`, `Hard` e `Soft`. A força em `light.shadowStrength` varia de 0 a 1. O projeto, a câmera e os materiais também precisam permitir a sombra. Veja [como as fontes locais são escolhidas](Sombras-locais-D3D12.md).
