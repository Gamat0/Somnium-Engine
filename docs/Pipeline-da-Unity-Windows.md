# Consultar a qualidade de um projeto Unity no Windows

Em **Recursos → Importar da Unity…**, escolha uma cena, um Prefab ou um material dentro de `Assets`. A prévia identifica a raiz do projeto quando `Assets` e `ProjectSettings` ficam lado a lado. Para arquivos avulsos ou um pacote, use **Pasta da Unity…** na prévia e selecione a raiz que contém `ProjectSettings/QualitySettings.asset`. O botão aparece quando a origem ainda não foi identificada.

Em **Comparar qualidade da origem**, alterne entre os níveis e confira o **Relatório da conversão**. A primeira escolha segue o índice de Windows (`Standalone`). O relatório também mostra o nível gravado no Editor (`m_CurrentQuality`), que pode ser diferente. Quando falta um índice válido para Windows, escolha um nível manualmente.

A consulta acompanha a [ordem de seleção documentada pela Unity](https://docs.unity.com/en-us/engine/6000.7/manual/render-pipelines/choose-a-render-pipeline/srp-setting-render-pipeline-asset).

1. Uma referência própria do nível de qualidade tem precedência.
2. Quando o nível indica `fileID: 0`, a prévia consulta o padrão em `GraphicsSettings.asset`.
3. Se ambos indicam ausência de atribuição, o relatório mostra **Built-in**. Uma referência quebrada, ambígua ou desconhecida produz **não resolvido**. Confira o GUID do arquivo `.meta`, o identificador do objeto e o script do pipeline.

Quando o importador identifica um script de pipeline URP ou HDRP, o relatório mostra o nome do arquivo, a revisão disponível e, para URP, a escala e a resolução da sombra principal quando presentes. O seletor muda apenas o diagnóstico. A imagem da prévia continua usando o renderizador da Somnium. A consulta preserva arquivos, IDs e edições locais e não interfere na identificação de lotes repetidos.

## Gradação na câmera importada

Quando todos os níveis de qualidade apontam para perfis URP com gradação LDR de 32 amostras por eixo, a câmera URP da cena local recebe esses dois parâmetros. O destino HDR da câmera é uma escolha independente. Se os níveis divergem, faltam dados ou o relatório foi anexado a um arquivo avulso, o leitor preserva a gradação geral. Mudar o nível na prévia apenas altera o relatório.

Na reprodução, a grade é usada com pós-processamento ativo e ajustes de cor neutros, exceto exposição. Ao combinar outras correções, bloom ou FXAA, a composição segue o fluxo geral de [volumes e câmera](Pipelines-Unity-Windows.md).

## Alcance da leitura

O importador consulta arquivos locais de texto em UTF-8. Lê os dois arquivos de configuração e procura os `.asset.meta` diretamente em `Assets/Settings` e `Assets`, sem percorrer subpastas adicionais. Ignora caminhos de rede e não segue vínculos de diretório durante essa consulta. Os limites são 64 níveis, 512 entradas por diretório, 16 KiB por metadado e 1 MiB por arquivo de configuração ou pipeline. Projetos com outras estruturas podem exigir conferência manual.

O diagnóstico descreve a configuração gravada em disco. Alterações em tempo de execução, perfis de compilação alternativos e a implementação de renderizadores personalizados ficam fora da análise.

Para repetir os testes com os binários de desenvolvimento disponíveis, execute `node tests/unity-package.mjs --settings-only`. Também é possível passar, depois dessa opção, o caminho para um ou mais arquivos `ProjectSettings/QualitySettings.asset` de projetos locais e ler o relatório no terminal.
