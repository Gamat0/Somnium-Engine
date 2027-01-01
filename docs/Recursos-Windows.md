# Importar e gerenciar recursos no Windows

Abra **Recursos > Importar arquivo…** e selecione um ou mais arquivos. Você também pode arrastar arquivos do Explorador para o editor com um projeto aberto. O lote é validado antes de entrar no projeto e gera uma etapa de desfazer. Se um arquivo for inválido, o projeto permanece como estava.

| Origem | Como fica no projeto |
| --- | --- |
| PNG, JPEG, GIF e WebP | Imagem incorporada. O WebP depende do codec do Windows. |
| BMP, TIFF e ICO | Primeiro quadro convertido para PNG |
| WAV PCM | Áudio mono ou estéreo, de 8 a 192 kHz, com 8, 16, 24 ou 32 bits |
| GLB | Modelo glTF 2.0 binário com triângulos e recursos incorporados |
| glTF 2.0 em JSON | Modelo GLB com os buffers e as imagens locais incorporados |
| [FBX](FBX-Windows.md) | Hierarquia, malhas, materiais, pesos e animações convertidos em GLB |
| [Pacote .unitypackage](Pacote-Unity-Windows.md) | Prévia das cenas e dos recursos disponíveis antes de importar o lote |
| Wavefront OBJ | Malha convertida em GLB durante a importação |
| C# | Arquivo de código do projeto, sujeito às regras do compilador |

O limite por arquivo é 32 MiB, inclusive após conversão. O projeto admite 2.000 recursos e 512 scripts, respeitando o tamanho máximo de 96 MiB do documento. Cada script pode ter até 250 mil caracteres.

Arquivos de mídia com mesmo nome e mesmos dados são reaproveitados. Nomes repetidos com dados diferentes recebem um sufixo numérico. Se o conteúdo de um script já existente mudar, use a opção de substituição para preservar as referências.

## Ver e substituir

Clique com o botão direito sobre uma textura, um modelo, um áudio ou um script na janela **Projeto**. Use **Gerenciar textura…**, **Prévia e referências…** ou **Gerenciar arquivo…** conforme o tipo.

- Confira o nome, o identificador e a prévia. Em modelos, arraste para orbitar, use a roda para zoom e dê um clique duplo para restaurar o enquadramento. Quando houver animação disponível, **Animar** reproduz o clipe padrão. No áudio, **Ouvir** e **Parar** controlam a reprodução.
- A lista de referências inclui cenas, prefabs, materiais e componentes C#. Selecione uma referência de cena e clique em **Localizar na cena** para abrir o objeto correspondente.
- Mude o nome ou clique em **Substituir arquivo…** e escolha um recurso do mesmo tipo. **Aplicar** mantém o identificador e os vínculos. Renomear um script preserva seu código.
- **Excluir do projeto** fica disponível quando não existem referências estruturadas. Confirme a exclusão da cópia incorporada. Verifique também referências construídas em tempo de execução por scripts.

O importador lê os arquivos originais sem alterá-los. Salve o projeto após a edição.

## glTF com arquivos separados

1. Exporte uma cena em glTF 2.0 com malhas trianguladas. Guarde o arquivo `.gltf`, os buffers e as texturas na mesma pasta local. As texturas e os buffers também podem ficar em subpastas.
2. Importe apenas o `.gltf`. Se arrastar o `.bin` junto, a Somnium verifica se o modelo o utiliza. Imagens selecionadas separadamente também entram como recursos independentes.
3. Abra a pasta **Modelos**. O recurso aparece como `.glb` e pode ser usado mesmo depois que as fontes forem movidas. Para receber uma nova exportação no mesmo objeto, abra **Prévia e referências… > Substituir arquivo…** e selecione o novo `.gltf`.

O importador aceita vários buffers, imagens em `bufferView` e URIs `data:` com Base64 ou octetos `%HH`. Use caminhos relativos com barras comuns, como `mapas/metal.png`. Espaços e letras acentuadas também podem ser codificados na URI. A leitura recusa URLs, caminhos absolutos nas referências, compartilhamentos de rede, links simbólicos ou físicos, junções, caminhos com `..` e fluxos alternativos do Windows.

A conversão preserva a hierarquia, índices, UVs, cores, [esqueletos, alvos de deformação e clipes](Animacao-GLB-Windows.md). Os mapas de cor base, normal, metal e rugosidade, oclusão e emissão usam as próprias imagens do arquivo. No Direct3D 12, use o primeiro canal UV (`TEXCOORD_0`). Prefira PNG ou JPEG. O WebP depende do codec do Windows.

Use posições de ponto flutuante `VEC3` e índices de triângulos sem dados esparsos. Desative a compressão Draco, Meshopt e KTX2 durante a exportação. O conversor aceita as extensões obrigatórias `KHR_materials_unlit` e `EXT_texture_webp`. Outras extensões opcionais podem ter efeitos diferentes entre renderizadores. O limite de 32 MiB também vale para o GLB completo. O editor aceita até 4.096 buffers e 1.024 imagens por modelo.

Para alterar a geometria de um arquivo estático, use **Abrir** na [Modelagem 3D](Modelagem-Windows.md). Essa operação converte a malha em faces editáveis e recalcula as coordenadas UV.

## Wavefront OBJ

O conversor preserva posições, normais e UVs. Aceita índices positivos ou relativos e faces de 3 a 512 vértices. Triangula polígonos côncavos e calcula normais de face quando faltam. O eixo V é ajustado para a convenção do glTF. A conversão usa um material neutro e ignora referências externas a MTL e texturas. Para materiais incorporados, importe GLB ou glTF.

## Testes

Depois de gerar a versão nativa, execute `node tests/windows-assets.mjs --both`. A suíte cria arquivos de teste, importa lotes, examina os recursos nas prévias, testa vínculos e exclusão, valida os projetos no processo de simulação e verifica a integridade dos arquivos de origem. As capturas de GPU e WARP ficam em subpastas próprias de `build`.

Execute `node tests/windows-gltf.mjs --both` para conferir a conversão de três buffers, cinco mapas de material, animação em duas instâncias, compatibilidade com Three.js e bloqueio de referências externas. O teste usa somente modelos e imagens gerados na pasta isolada.
