# Materiais e volumes da Unity no Windows

O importador traduz dados serializados para materiais PBR ou sem iluminação, luzes e volumes editáveis da Somnium. A prévia e o jogo usam Direct3D 12. Não é preciso instalar a Unity na máquina de destino.

## Laboratório de luz

Escolha **Tutoriais → Laboratório de luz** ou abra `Somnium.exe --luzes`. Pressione F5. Alterne com Espaço ou use 1 para materiais sem volume, 2 para o perfil URP, 3 para o perfil HDRP e 4 para Órbita de âmbar. A legenda identifica a origem de cada esfera. As três primeiras cenas compartilham seis materiais e sete imagens. A câmera e o fundo foram ajustados para comparar os perfis. Em edição, abra **Cena → Volume URP** e **Ferramentas → Volumes e pós-processamento** para comparar o resultado com e sem cada efeito.

Pressione **M** para acender a esfera URP-Lit com emissão azul e alterar o acabamento. Pressione de novo para restaurar a superfície. Em [Alterar uma superfície no C#](API-Unity-Windows.md) há um exemplo com `Shader.PropertyToID`, cor HDR e suavidade. O arquivo `Perfis.cs` do laboratório inclui a recuperação dos valores originais. **C** aplica ou retira um `MaterialPropertyBlock` alaranjado nessa esfera. Nas cenas 2 e 3, use **V** para zerar e restaurar o peso do volume ou **H** para baixar a exposição em dois pontos. **T** alterna a gradação **Cinema âmbar**. Os atalhos funcionam juntos.

A quarta cena explica a [pilha de câmeras](Pilha-de-cameras.md) e os [passes de tela](Passes-de-tela.md). O desenho conserva a cor entre camadas e oferece controle de profundidade por sobreposição. A Somnium usa uma Base principal e sua pilha. O botão de pós-processamento da Base atua sobre toda a composição. Veja também a [ordem de renderização da URP](https://docs.unity3d.com/6000.0/Documentation/Manual/urp/cameras-advanced.html).

## Trazer uma cena

1. Na origem, use serialização em texto. Selecione no importador da Somnium um `.unitypackage` ou reúna a cena `.unity`, os prefabs, materiais `.mat`, grafos `.shadergraph`, mapas PNG, JPEG ou WebP e os perfis de volume `.asset`. Para arquivos avulsos, mantenha cada `.meta` ao lado do original.
2. Na prévia, escolha o material. O título identifica o shader de origem reconhecido por GUID e, no Standard, pelo identificador interno. Confira no relatório as texturas ausentes, propriedades omitidas e aproximações. Use **Adicionar arquivos…** para completar referências antes de importar.
3. Examine as cópias na biblioteca. O inspetor permite escolher a mistura, as faces visíveis, o corte de alfa, a orientação da normal e a intensidade da emissão. Em **Volumes e pós-processamento**, alterne entre **Original** e **Resultado**. Ctrl+Z desfaz a importação.

## Conversão de superfícies

| Origem | Como a Somnium interpreta os dados |
| --- | --- |
| Built-in Standard | `_Color` e `_MainTex`. A suavidade vem de `_Glossiness` sem mapa ou do alfa escolhido com `_GlossMapScale`. O modo distingue opaco, recorte e transparência. |
| URP Lit | `_BaseColor` e `_BaseMap`. O alfa do mapa metálico ou do albedo multiplica `_Smoothness`. Oclusão e força da oclusão são independentes. |
| URP Simple Lit | Aproximação por PBR dielétrico. Usa a suavidade gravada no alfa de `_SpecColor` ou da cor base conforme o canal e o tipo de superfície. Pode aproveitar o alfa de `_SpecGlossMap`. |
| URP Unlit | Cor e mapa base sem iluminação direta, com mistura e recorte. |
| HDRP Lit | `_BaseColorMap`, `_NormalMap`, `_MaskMap`, cor base, emissão e intervalos de remapeamento. O azul da máscara, que modula detalhes, fica fora da conversão. |
| HDRP Unlit | `_UnlitColor`, `_UnlitColorMap` e emissão independente da luz no Windows. |

A Somnium cria mapas ORM em PNG linear de 8 bits. O vermelho recebe a oclusão do verde da origem, o verde recebe 1 menos a suavidade e o azul recebe o metal do vermelho. As máscaras HDRP aplicam os limites mínimo e máximo antes da inversão de suavidade. Os dados do mapa são preservados até onde o alfa vale zero. Quando a textura já contém o fator final, o multiplicador correspondente fica em 1 no inspetor. A resolução segue o primeiro mapa disponível na ordem metal, suavidade e oclusão, limitada a 4096 por eixo. O relatório avisa quando há reamostragem por vizinho mais próximo.

O albedo opaco dispensa o alfa da textura. O recorte mantém a escrita de profundidade e compara o alfa com o limiar. Superfícies transparentes são ordenadas pela profundidade da origem da malha. A mistura aditiva tem passe próprio. Pré-multiplicação e multiplicação usam uma aproximação alfa. A orientação das faces acompanha espelhamentos. A escala de normais tangentes vai de 0 a 4, com inversão do verde conforme o `.meta`. Os mapas compartilham a transformação UV do albedo. Repetições negativas precisam de revisão.

A cor HDR de emissão é tratada como linear e separada em matiz sRGB e intensidade de até 65504. A conversão respeita a palavra-chave `_EMISSION` quando o Standard ou a URP trazem a lista de palavras-chave. A cor `_EmissiveColor` do HDRP já contém a potência.

As referências de canais são o [manual de suavidade do Standard](https://docs.unity3d.com/es/530/Manual/StandardShaderMaterialParameterSmoothness.html), as entradas de [Lit](https://github.com/Unity-Technologies/Graphics/blob/master/Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl) e [Simple Lit](https://github.com/Unity-Technologies/Graphics/blob/master/Packages/com.unity.render-pipelines.universal/Shaders/SimpleLitInput.hlsl) da URP e as propriedades de [Lit](https://github.com/Unity-Technologies/Graphics/blob/master/Packages/com.unity.render-pipelines.high-definition/Runtime/Material/Lit/LitDataIndividualLayer.hlsl) e [Unlit](https://github.com/Unity-Technologies/Graphics/blob/master/Packages/com.unity.render-pipelines.high-definition/Runtime/Material/Unlit/UnlitData.hlsl) do HDRP.

## Shader Graph em texto

Selecione o `.shadergraph` junto com os materiais `.mat`, as imagens e os respectivos arquivos `.meta`. O importador identifica o grafo pelo GUID em `m_Shader`. Propriedades expostas usam o valor gravado no material quando disponível. Um grafo sem material associado no lote usa os valores padrão.

O leitor aceita GraphData versão 3 com objetos JSON consecutivos, até 4 MiB por arquivo. Os destinos Lit e Unlit de Built-in, URP e HDRP devem concordar sobre a superfície. O resultado é um material editável. A conversão calcula o valor das expressões na importação e preserva as texturas compatíveis. A topologia do grafo fica no arquivo de origem.

### Expressões de fragmento

- **Valores** incluem cores comuns e HDR, escalares, vetores de duas a quatro componentes, propriedades, portas literais e ligações por Redirect. Use Split para escolher um canal e Combine para formar vetores a partir de escalares.
- **Cálculos** incluem Add, Subtract, Multiply, Divide, Minimum, Maximum, Lerp, Clamp, Saturate, One Minus, Absolute e Negate. A matemática das cores usa luz linear. Os escalares se repetem nos canais do vetor e entradas vetoriais de tamanhos diferentes seguem o menor vetor conectado, como em [Lerp](https://docs.unity3d.com/Packages/com.unity.shadergraph@17.0/manual/Lerp-Node.html).
- **Texturas** usam Sample Texture 2D com amostrador padrão. É possível multiplicar uma amostra por uma constante ou dividi-la por uma constante diferente de zero. Para tingir uma textura com duas cores, combine as cores com Lerp primeiro e multiplique a amostra pelo resultado.

| Entrada | Como preparar o grafo |
| --- | --- |
| Base Color | Use uma cor, um vetor ou a saída RGBA da amostra de cor. A Somnium limita a cor base a 0–1 por componente. |
| Alpha e Alpha Clip Threshold | Use valores escalares. Para transparência da textura, ligue o canal A da mesma amostra de Base Color a Alpha diretamente ou por Split. |
| Emission | Use cor HDR ou uma amostra RGBA com um fator de emissão, por exemplo uma textura de letreiro multiplicada por 3. |
| Normal em espaço tangente | Em Lit, use uma amostra no modo Normal em espaço tangente, direta ou ligada a [Normal Strength](https://docs.unity3d.com/Packages/com.unity.shadergraph@17.0/manual/Normal-Strength-Node.html). A intensidade aceita valores de 0 a 4. Entre 0 e 1, a alteração do componente Z é aproximada. |
| Metallic, Smoothness e Occlusion | Use escalares ou um canal R, G, B ou A de uma amostra comum, diretamente ou por Split. A Somnium gera um mapa ORM com oclusão, rugosidade e metal nessa ordem. A rugosidade equivale a 1 menos a suavidade. |

Quando a imagem está marcada como sRGB, o leitor lineariza os canais de cor usados em máscaras. O alfa permanece linear. Para preservar os valores originais dos canais de uma máscara de dados, desative sRGB na origem e inclua o arquivo `.meta` com `sRGBTexture: 0`.

### Coordenadas de textura

Use UV0 ou conecte [Tiling And Offset](https://docs.unity3d.com/Packages/com.unity.shadergraph@17.0/manual/Tiling-And-Offset-Node.html) à entrada UV. A escala multiplica as coordenadas antes da soma do deslocamento. Os valores podem vir de propriedades Vector2 ou de expressões constantes. Se a propriedade Texture2D usar a transformação do material, ela se aplica em seguida. Por exemplo, uma repetição de 2 × 4 no grafo seguida de 3 × 1 no material produz 6 × 4 no Inspetor. O deslocamento vertical é convertido para a origem superior da Somnium.

As texturas do mesmo material compartilham escala e deslocamento. Se um canal secundário exigir coordenadas diferentes, o relatório identifica o canal omitido. Confira o mapa base, a emissão e as normais no Inspetor antes de ajustar a iluminação.

### Limites da conversão

Para entradas constantes ou propriedades conhecidas, o importador também calcula **Step**, **Smoothstep**, **Power**, **Fraction**, **Remap**, **Dot Product** e **Length**. O resultado fica gravado no material. Esses nós não executam uma operação por pixel em uma textura. Intervalos vazios de Remap, limites invertidos de Smoothstep e potências sem resultado real válido geram diagnóstico.

Cada saída admite até 64 visitas a nós e até oito níveis de operações por cadeia. Um valor literal em Multiply precisa de outra entrada que defina seu tipo. Ciclos, matrizes, operações entre duas amostras, mistura por pixel e divisão por zero geram diagnóstico. Para usar um vetor em uma entrada escalar, selecione explicitamente um canal.

O leitor trata o arquivo como dados. Ele não executa funções, compila trechos de HLSL nem procura caminhos descritos no grafo. Um destino incompatível, uma cor base sem tradução, um alfa obrigatório sem tradução ou uma imagem base ausente impedem a criação daquele material. Uma ligação incompatível em canal secundário gera aviso e preserva os demais canais. O [guia de subgrafos e URP Fullscreen](Subgrafos-Unity.md) descreve os destinos, as portas aceitas e os casos de recusa. Subgrafos com código personalizado, deformação de vértices, UVs animadas, normais em espaço de mundo e amostradores personalizados exigem revisão.

## Luz direta e materiais

Em câmeras com perfil URP, a luz direta combina a cor difusa e o reflexo conforme a metalicidade, a rugosidade e a direção do observador. Em superfícies muito polidas, há uma largura mínima para o reflexo. Use uma esfera e uma luz direcional para comparar dois materiais sob o mesmo ângulo.

Para luzes pontuais e holofotes, a câmera Base escolhe a atenuação. Os perfis URP e HDRP usam um piso de distância de 1 cm no cálculo da energia. Em HDRP, a fonte padrão inclui um raio de 2,5 cm. Sem perfil, permanece o piso de 10 cm. O fim do alcance é comum aos três. A gradação de cor tem [condições próprias de importação](Pipeline-da-Unity-Windows.md#gradação-na-câmera-importada).

## Ambiente e perfis

O fundo da câmera permanece independente da cor de neblina. O [Skybox](Skybox-Windows.md) usa a luz de `RenderSettings.sun`. Uma câmera de sobreposição preserva o céu da Base. No Windows e na Web, a neblina linear, exponencial ou exponencial quadrática usa a profundidade a partir do plano de corte próximo da câmera. A mistura ocorre em luz linear. Luz ambiente plana usa a mesma cor no céu e no chão. Gradientes usam dois hemisférios, sem a cor do equador.

Cada componente Volume da cena referencia seu perfil por GUID e identificador de arquivo. Os efeitos são resolvidos pelos IDs internos do perfil. A importação preserva peso, estado e ordem por prioridade. Cada efeito ativo substitui apenas os parâmetros marcados com `m_OverrideState`. No painel, marque um parâmetro para substituí-lo ou desmarque para herdar o resultado anterior. Arrastar uma barra habilita o parâmetro. Os volumes criados em versões anteriores continuam aplicando todos os controles.

- **Bloom** usa intensidade, limiar convertido de gama para luz linear e dispersão adaptada ao desfoque da Somnium. Consulte os parâmetros da [URP](https://github.com/Unity-Technologies/Graphics/blob/master/Packages/com.unity.render-pipelines.universal/Runtime/Overrides/Bloom.cs) e do [HDRP](https://github.com/Unity-Technologies/Graphics/blob/master/Packages/com.unity.render-pipelines.high-definition/Runtime/PostProcessing/Components/Bloom.cs).
- **Vignette** usa intensidade, cor, suavidade e centro. **Color Adjustments** fornece exposição em EV, contraste, saturação, matiz e filtro. **White Balance** fornece temperatura e balanço verde/magenta.
- **Tonemapping** usa a curva fílmica da Somnium com fator 0 para None, 0,5 para Neutral e 1 para ACES. Há também adaptação da intensidade de granulação, distorção da lente e aberração cromática.
- **Volumes locais** usam o primeiro BoxCollider ou SphereCollider ativo. A posição mundial considera os pais e a caixa conserva rotação e dimensões. A influência na transição segue o peso multiplicado por 1 menos o quadrado da distância relativa. A posição, a rotação, a escala, a camada e a ativação acompanham o objeto. Alterar a forma do colisor após a conversão exige ajustar também o volume.
- **Lift Gamma Gain** converte os três vetores com as respectivas máscaras de substituição. A Somnium aplica uma curva própria de cor em luz linear. Experimente o [exemplo em C#](Volumes-CSharp.md) e confira o resultado nas áreas claras e escuras.
- **Channel Mixer** combina as entradas R, G e B em cada um dos três canais de saída. **Split Toning** permite tingir sombras e realces com balanço próprio. O cinza #808080 mantém o tom original.

## Câmera e objetos de referência

No **Inspetor** da câmera, ajuste os cortes próximo e distante. Em **Camadas visíveis** escolha os objetos desenhados. Em **Camadas de volume** escolha os efeitos considerados, mesmo que o objeto do volume esteja fora da máscara de visibilidade. **Origem dos volumes** indica o objeto usado para avaliar a distância. Escolha o jogador para que uma câmera afastada perceba a entrada dele na região.

Em **Ferramentas → Volumes e pós-processamento**, o seletor **Objeto** liga o volume a um objeto da cena sem mover a região. O vínculo mantém o centro e as dimensões relativos à transformação no momento da associação. A camada passa a ser a do objeto. Escolha **Independente** para soltar o vínculo e conservar a forma na posição atual. O [guia de volumes em C#](Volumes-CSharp.md) explica como controlar os perfis em execução.

**Suavizar bordas (FXAA)** atua na imagem da câmera antes das sobreposições do jogo. O filtro usa o contraste de luminância para suavizar bordas, mesmo se a máscara excluir todos os volumes. Desligar o pós-processamento da câmera também desliga o FXAA. A importação lê o modo rápido da [câmera URP](https://docs.unity3d.com/ja/Packages/com.unity.render-pipelines.universal%4014.0/api/UnityEngine.Rendering.Universal.AntialiasingMode.html) e o equivalente do HDRP. Outros modos produzem um aviso.

## Limites

Os dados são adaptados à iluminação e aos efeitos da Somnium. Shaders personalizados em código, classes de renderização C# personalizadas e a instalação automática de Renderer Features da Unity, perfis com referências externas de efeitos, lightmaps, cubemaps, reflexões de sondas, refração, camadas de detalhe, múltiplas Bases simultâneas, SMAA e TAA exigem revisão. Um perfil avulso precisa da cena que o referencia. Cada cena aceita até 16 volumes. Materiais externos se vinculam à primeira entrada de uma primitiva. Modelos GLB, FBX e OBJ usam sua própria aparência. A exportação Web aproxima a neblina exponencial por exponencial quadrática e o material sem luz da Web não reproduz a emissão adicional.

## Conferência

Com o núcleo, a biblioteca, a DLL gráfica e o runtime Windows recompilados na mesma versão, execute `node tests/unity-package.mjs`. O teste gera entradas sintéticas, valida o projeto e mede canais e pixels em WARP. Inclui metal sob alfa zero, mapas separados, emissão HDR, recorte, mistura, faces espelhadas, neblina, caixa girada e seleção de parâmetros do perfil. Os testes de grafos Lit e Unlit cobrem expressões vetoriais, cor linear, textura com alfa independente, coordenadas UV, normais, emissão e máscaras. Incluem rejeições de JSON truncado, IDs repetidos, ciclos, profundidade excessiva, divisão por zero e funções personalizadas ligadas à cor base.

O terminal indica a pasta `build/unity-package-check-*` da execução. Ao conferir uma cena importada, compare a imagem com e sem os efeitos do perfil. Desative um volume por vez e verifique se a câmera respeita a máscara e o ponto de amostragem. A conversão usa o renderizador da Somnium e pode produzir diferenças visuais em relação ao projeto de origem.
