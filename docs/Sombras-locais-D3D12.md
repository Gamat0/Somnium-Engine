# Sombras locais no Direct3D 12

Uma luz 3D do tipo `spot` ou `point` pode projetar sombras dinâmicas sobre a cena. Ative `shadows` no projeto e na luz. A câmera aceita `renderShadows` e cada malha aceita `cast` e `receive`. Os três últimos controles aceitam omissão e ficam ligados por padrão. A luz sem sombra continua iluminando.

## Filtros de sombra

`light.hardShadows` ligado escolhe **Hard**. A luz usa uma comparação direta com a profundidade do texel mais próximo. O shader desloca a referência de profundidade até o centro desse texel pelo plano receptor. Para o sol, profundidades menores estão mais perto da luz. No atlas local, a comparação é invertida. As duas implementações preservam a força da sombra e a transição onde termina o mapa. Em baixa resolução podem aparecer degraus ou cintilação na silhueta em movimento.

O padrão **Soft** mantém nove amostras de comparação bilinear no sol e o filtro triangular 4 × 4 no atlas local. O filtro atua na borda projetada pelo objeto. A penumbra angular do cone do holofote é um ajuste independente. Desligar `shadows` ou definir força zero pula a projeção em qualquer filtro.

## Modos de projeção

Com `mesh.cast` ativo, o campo `mesh.shadowMode` controla como primitivas e partes GLB entram nos mapas do sol, do holofote e da pontual.

| Modo da cena | Flags da DLL além de `SG_CastShadow` | Resultado |
| --- | --- | --- |
| Omitido | Nenhuma | O mapa usa o descarte de faces da superfície |
| `"only"` | `SG_ShadowsOnly` (536870912) | Omite cor e profundidade da câmera, mesmo sem uma luz com sombras. No editor a máscara de seleção continua disponível |
| `"twoSided"` | `SG_TwoSidedShadow` (1073741824) | Desativa o descarte de faces só nos mapas. A câmera conserva o lado, a orientação e o recorte originais |

A ausência de `SG_CullBack` e `SG_CullFront` já significa duas faces. A opção de sombra mantém o mesmo resultado nesse caso. A DLL aceita combinar os dois bits. A seleção usa o lado visível da câmera e respeita objetos à frente. A submissão decide os passes antes da rasterização, inclusive para materiais com programa próprio.

## Força e energia

A propriedade `light.shadowStrength` varia de 0 a 1 e assume 1 se omitida. A fração de luz que chega ao material é `1 − força × (1 − visibilidade)`. O cálculo ocorre em RGB linear, depois da queda com a distância e da penumbra angular. Com força 0,5 e oclusão total, a luz direta dessa fonte cai para a metade. Ambiente, emissão, as outras fontes e o céu mantêm sua energia. A codificação sRGB e os efeitos de câmera podem mudar a proporção observada na tela.

| Entrada nativa | Uso |
| --- | --- |
| `SGLocalLight.cone[0]` | Cosseno da meia abertura interna do holofote |
| `SGLocalLight.cone[1]` | Força da sombra local. Zero a desativa |
| `SGLocalLight.cone[2]` | Reservado. A DLL grava o índice da primeira face na cópia para a GPU |
| `SGLocalLight.cone[3]` | Zero para Soft, 1 para Hard |
| `SGFrame.sunDirection[3]` | `(hard ? 2 : 0) + (1 − força solar)`. Zero mantém a sombra suave integral dos clientes antigos |

O aplicativo envia as luzes por `sg_lights` quando houver uma sombra local ativa, inclusive com até quatro fontes. As quatro posições embutidas em `SGFrame` permanecem compatíveis e não carregam a força local. A DLL conserva o tamanho das estruturas e todas as funções anteriores. Atualize a DLL e `Scene.hlsl` juntos.

## Consulta das fontes pelo editor

Depois de cada chamada bem-sucedida a `sg_render_camera` ou `sg_render`, consulte `int sg_shadow_source(void* context, int slot)`. Os slots 0 e 1 são os dois holofotes por prioridade. O slot 2 é sempre a pontual, mesmo se ela ocupar as primeiras faces do atlas. O retorno é o índice de base zero no vetor original de `sg_lights` usado pela câmera. Para exibir nomes, guarde os IDs das entidades na ordem desse vetor e leia os três valores antes de renderizar outra câmera.

Uma vaga sem fonte vale `-1`, assim como uma consulta com contexto nulo ou slot fora de 0 a 2. Antes da primeira câmera, após `sg_clear` e após um quadro sem geometria, os três valores são `-1`. Preparar outra lista ou falhar ao desenhar a próxima câmera preserva a última seleção válida. A consulta lê três índices mantidos na CPU, sem sincronização com a GPU. Ela informa a escolha do atlas, inclusive se a projeção não escurecer nenhum pixel. O sol e as luzes 2D ficam fora da lista.

## Orçamento e limites

- Por câmera a DLL seleciona até **dois holofotes e uma pontual**. Ordena cada tipo pela potência multiplicada pelo maior canal RGB linear e dividida por `1 + distância² ao olho`. Empates seguem a ordem da cena. A seleção é discreta e pode trocar de fonte em movimento. Usa a caixa de alcance contra a câmera, de modo conservador. Um cone voltado para fora ainda pode ocupar vaga se sua caixa interceptar a vista.
- O atlas D32 de 2048 × 1024 tem oito faces de 512 × 512 e ocupa 8 MiB de texels antes do alinhamento. Ele é criado sob demanda e reutilizado entre quadros e câmeras. A luz pontual usa seis faces. O sol mantém seu mapa separado. A estatística de lotes de sombra inclui os dois passes.
- A luz com alcance positivo usa esse alcance como plano distante. Com alcance não positivo, apenas a **sombra** se dissolve suavemente entre 90 e 100 unidades. Geometria antes do plano próximo fica fora da projeção. O plano próximo vale `min(0,05 × alcance, clamp(alcance / 4096, 0,001, 0,05))`.
- Cada face testa as caixas dos objetos contra sua própria projeção. Isso preserva sombras de objetos fora do enquadramento principal. Lotes compatíveis reutilizam as instâncias e mantêm os recortes de alfa e a orientação das faces. Materiais translúcidos têm o mesmo corte mínimo de alfa de 0,02 do sol.
- A profundidade local é invertida para preservar contato a longa distância. Em Soft, quatro leituras agrupadas cobrem 16 comparações de profundidade em uma janela triangular 4 × 4. O viés acompanha a inclinação do plano receptor em cada texel. As duas fileiras de guarda de cada borda recebem geometria real para filtrar nas costuras do cubo. O filtro é espacial, sem histórico temporal ou simulação de fonte extensa. Aberturas extremas e objetos muito finos continuam sujeitos à resolução do mapa.

## Verificação isolada no Windows

Execute na raiz da Somnium com as ferramentas locais já provisionadas. O alvo abaixo fica separado dos binários de distribuição. `Smoke.exe` exercita a placa detectada e o WARP. `SceneChecks` compila os fontes de renderização e a classe de apoio da interface no próprio projeto de teste, sem referência de projeto ao editor.

```powershell
$ErrorActionPreference = 'Stop'
$target = "$pwd/build/Graficos-017"
$prefix = (Get-Content .local/windows-tools.txt -Raw -Encoding UTF8).Trim()
$env:Path = "$prefix/w64devkit/bin;$env:Path"
$env:DOTNET_ROOT = "$pwd/.deps/dotnet"
$env:DOTNET_CLI_HOME = "$target/home"
$env:NUGET_PACKAGES = "$pwd/.deps/nuget"
New-Item -ItemType Directory -Path "$target/shaders/d3d12" -Force | Out-Null
Copy-Item shaders/d3d12/Scene.hlsl "$target/shaders/d3d12" -Force
$flags = @('-std=c++20','-O2','-Wall','-Wextra','-static','-s','-DUNICODE','-D_UNICODE','-finput-charset=UTF-8')
& g++.exe @flags -shared -DSOMNIUM_GRAPHICS_BUILD native/d3d12/Renderer.cpp native/d3d12/Animation.cpp -o "$target/Somnium.Graphics.dll" "-Wl,--out-implib,$target/libgraphics.a" -ld3d12 -ldxgi -ld3dcompiler_47 -luser32
if ($LASTEXITCODE) { throw 'DLL' }
foreach ($name in 'Smoke','LocalShadowBench','LocalShadowGallery') {
    & g++.exe @flags "native/d3d12/$name.cpp" "$target/libgraphics.a" -o "$target/$name.exe" -luser32
    if ($LASTEXITCODE) { throw $name }
}
& "$env:DOTNET_ROOT/dotnet.exe" build tests/d3d12-local/SceneChecks.csproj --artifacts-path "$target/isolated" -m:1 -v:q
if ($LASTEXITCODE) { throw 'SceneChecks' }
$out = "$target/isolated/bin/SceneChecks/debug"
Copy-Item "$target/Somnium.Graphics.dll" $out -Force
Push-Location $target
try {
    & ./Smoke.exe
    if ($LASTEXITCODE) { throw 'Smoke' }
    & "$env:DOTNET_ROOT/dotnet.exe" "$out/SceneChecks.dll"
    if ($LASTEXITCODE) { throw 'SceneChecks' }
    & ./LocalShadowBench.exe
    if ($LASTEXITCODE) { throw 'LocalShadowBench' }
    & ./LocalShadowGallery.exe
    if ($LASTEXITCODE) { throw 'LocalShadowGallery' }
} finally {
    Pop-Location
}
```

A galeria grava `sem.bgra`, `meia.bgra`, `com.bgra`, `rigida.bgra` e `movida.bgra` em BGRA8 sRGB, 960 × 540, sem cabeçalho. Use `--warp` em outra pasta com a DLL e o shader para preservar a primeira captura. A medição usa timestamps da GPU, 20 quadros de aquecimento e 81 amostras por cenário. Para comparar com a versão anterior, execute o mesmo medidor com `--baseline` ao lado de cópias da DLL anterior e do respectivo shader em `shaders/d3d12`.
