# Modelos GLB animados no Windows

Importe um **GLB** com recursos incorporados ou um [glTF 2.0 com arquivos separados](Recursos-Windows.md#gltf-com-arquivos-separados) pelo menu **Recursos > Importar arquivo…**. Na pasta de modelos, abra **Prévia e referências…**. Arraste a prévia para girar a câmera e use a roda para aproximar ou afastar. Se o modelo tiver clipes, use **Animar** e **Pausar** para conferir a primeira animação.

Crie um objeto a partir do modelo. Abra **Malha → Clipe** e selecione a animação pela lista de nomes e durações. O campo `clip` aceita tanto o nome quanto um índice como `#0`. Se o nome não for encontrado, a primeira animação é reproduzida. Duplique o objeto e atribua outro clipe para ver poses diferentes da mesma malha. A animação segue o relógio da cena e reinicia ao fim do clipe.

## Recursos de animação

- Transformações de nós com translação, rotação e escala, incluindo hierarquias e nós com matrizes estáticas.
- Articulações definidas em `skins`, conjuntos `JOINTS_n` e `WEIGHTS_n`, pesos inteiros normalizados ou de ponto flutuante, matrizes inversas de ligação opcionais e pesos de vários ossos por vértice.
- Alvos de deformação, também chamados de *morph targets*, para posição e normal. A malha define pesos iniciais que podem ser sobrescritos por nó e animados por clipe.
- Interpolação `STEP`, `LINEAR` e `CUBICSPLINE`. Os canais de rotação linear usam interpolação esférica entre quaternions.
- Atributos intercalados e esparsos, incluindo alvos que alteram apenas parte da malha.

O editor reproduz esqueletos já criados em uma ferramenta 3D. O [Hangar do Lume](FBX-Windows.md) demonstra a mistura de clipes controlada em C# com `Animator.CrossFadeInFixedTime`. Edite articulações e pesos em sua ferramenta 3D antes de importar. O formato de vértice atual usa posição, normal, UV e cor. Atributos de tangente não entram na deformação. A geometria precisa estar triangulada. Extensões de compressão de geometria não são decodificadas pelo leitor nativo.

## Caminho de renderização

A CPU calcula a pose em C# antes do envio ao Direct3D 12. A malha original fica intacta. As deformações de posição e normal são aplicadas antes da mistura das transformações dos ossos. Cada instância possui seu próprio buffer de saída e pode escolher um clipe diferente. O renderizador reaproveita os buffers em poses repetidas e mantém a seleção por raio sincronizada com a malha exibida.

Na ausência de normais, o renderizador as recalcula a partir dos triângulos deformados. Com normais fornecidas, a transformação considera escala não uniforme e espelhamento. O HLSL recebe os vértices já deformados para as etapas normais de desenho e sombras.

## Amostras e verificação

Após gerar a versão nativa e instalar as dependências da Somnium, execute `node tests/windows-glb.mjs`. A pasta indicada no terminal terá duas amostras originais, capturas com a GPU e com o adaptador de software WARP, além das posições usadas na comparação com o cliente Web.

- **bandeira.glb** usa 5.917 vértices, sete articulações, uma deformação de tecido e dois clipes chamados **Vento** e **Retorno**. Importe o arquivo e use uma cópia do modelo para cada clipe.
- **faixas.glb** usa seis vértices para isolar o efeito dos pesos, rotações, escalas e alvos esparsos.

O teste compara os vértices das duas poses da bandeira com o carregador glTF do cliente Web. Também compara os pixels de seis pares de capturas e testa dados inválidos, reutilização dos buffers, hierarquias, seleção e preservação de malhas estáticas. Em uma máquina sem GPU compatível, `node tests/windows-glb.mjs --warp` executa apenas a parte de software.
