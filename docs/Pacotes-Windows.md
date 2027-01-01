# Compartilhar recursos entre projetos

Abra **Gerenciador de pacotes** nas ferramentas do editor Windows. O formato `.somniumpack` contém um documento JSON em UTF-8. A troca é local, sem conta, servidor, registro de pacotes ou instalação de programas adicionais.

## Criar um pacote

1. Em **Criar pacote**, marque recursos, materiais, scripts C# ou prefabs. Se um recurso já estava selecionado no projeto, a janela começa com esse item marcado.
2. Filtre por tipo ou nome. **Marcar visíveis** acrescenta os resultados da busca à seleção. **Limpar** desmarca todas as escolhas, inclusive as ocultas pelo filtro.
3. Clique no nome de um item para conferir seu identificador e suas dependências. A marca de corrente identifica uma dependência automática. Marque-a explicitamente para mantê-la mesmo que depois retire o item que a utiliza.
4. Use **Salvar pacote**. A Somnium valida a seleção isoladamente e cria um arquivo novo. Um arquivo existente fica preservado. Confira o nome e o autor do projeto, incluídos no pacote junto com os itens selecionados, antes de compartilhar.

O atalho **Ctrl + F** ativa a busca. Com a lista em foco, use as setas para navegar e **Espaço** para marcar ou desmarcar. **Ctrl + Enter** inicia a ação principal da janela.

## Importar no destino

1. Abra o projeto de destino e use **Abrir pacote**. A janela mostra o conteúdo do arquivo, as dependências, os IDs e os nomes propostos. Revise os scripts antes de usar código de outra pessoa. Você pode importar apenas parte do pacote.
2. Se um prefab tiver uma regra de troca de cena, abra **Mapear cenas**. As cenas completas ficam no projeto de origem. O editor procura o mesmo ID e, em seguida, um nome único no mesmo modo 2D ou 3D. Escolha manualmente o destino de cada regra que ficou sem correspondência.
3. Confira os itens que serão acrescentados ou reutilizados. Pressione **Validar e importar**. O editor valida o pacote e uma cópia da biblioteca de destino. A verificação de C# usa o compilador. A de Lua lê a sintaxe. Nenhum script do projeto é executado durante a importação.
4. A operação entra no histórico de uma só vez. **Ctrl + Z** desfaz a importação no editor principal. **Ctrl + S** grava o projeto.

O editor conserva os itens locais. Quando encontra um item equivalente com o mesmo nome, reutiliza o existente. Se o identificador já pertencer a outro conteúdo, reserva um novo e atualiza os vínculos correspondentes. Nomes repetidos de materiais, recursos e prefabs podem receber um sufixo como `(2)`. Reimportar a mesma versão reutiliza as cópias equivalentes. Um C# diferente com o mesmo nome interrompe a operação. Renomeie a classe e o arquivo na origem ou retire-os da seleção.

## Dependências e limites

- Materiais incluem a textura associada. Os prefabs incluem texturas, modelos, imagens de interface, sons, materiais, componentes C#, outros prefabs e destinos de regras de criação. Referências circulares entre regras de criação podem ser compartilhadas.
- O editor procura tipos C# declarados em outros arquivos e chamadas simples com nome ou ID literal de prefab em `Instantiate`, `Game.Spawn` e `spawn`. Por exemplo, escolher `Piloto.cs` em Órbita Zero também seleciona o prefab Pulso e seu script.
- A análise de dependências de código é textual. Revise as escolhas quando usar nomes calculados, reflexão, métodos de extensão, expressões interpoladas ou tipos com o mesmo nome em espaços diferentes. Inclua manualmente as dependências que só são determinadas durante o jogo.
- O editor reescreve vínculos estruturados e preserva o código-fonte. Quando uma colisão mudaria o destino de uma chamada literal reconhecida, resolva o conflito na origem para poder importar.
- A hierarquia, as referências locais entre objetos do mesmo prefab e os valores das instâncias permanecem juntos. Referências `GameObject` a objetos externos ao prefab precisam ser resolvidas antes da exportação.
- Nós de ação dos gráficos de lógica seguem as mesmas regras de remapeamento de cenas e de criação de prefabs. As juntas físicas preservam o corpo de destino local ou a âncora no mundo. Inclua os dois corpos no mesmo prefab para compartilhar uma junta entre objetos.
- Cenas completas, configurações, traduções e progresso de partidas ficam fora do pacote. Para compartilhar traduções, use o [CSV da janela de configurações](Configuracoes-Windows.md).
- O arquivo tem limite de 64 MiB. Há limites de 32 MiB por mídia, 32 MiB de fontes C# ao todo, 250 mil caracteres por script, 2.000 recursos, 1.000 materiais, 512 scripts e 500 prefabs. Há até 4.096 objetos por prefab e 32.768 objetos por pacote. O projeto resultante deve caber em 96 MiB.

## Formato e verificação

Um pacote v1 usa `format` igual a `somnium.package`, `version` e `model` iguais a `1`. Os campos `id`, `name` e `author` identificam a origem. `roots` descreve a seleção explícita por categoria e ID. `assets`, `materials`, `scripts` e `prefabs` usam as estruturas do projeto. `scenes` contém somente o ID, o nome e o modo dos destinos necessários. O importador lê o documento em memória, confere cabeçalhos de mídia e formato e recusa arquivos com dados incompatíveis. O jogo continua dependendo do suporte do player aos formatos de mídia.

Na raiz do código-fonte, com o SDK local e a distribuição de desenvolvimento Windows disponíveis, execute `node tests/windows-packages.mjs`. O teste percorre o modelo e os cinco jogos de exemplo. Também verifica ciclos de dependências, colisões simultâneas, referências locais, erros de compilação, preservação de arquivos existentes e reimportação sem duplicatas.
