# Busca rápida e organização dos painéis no Windows

Pressione **Ctrl+K** ou clique na lupa da barra superior. Digite parte do nome, escolha um resultado com **↑** e **↓** e leia o caminho e a ação à direita. Nomes exatos vêm primeiro. A busca aceita palavras sem acentos e ignora diferenças entre maiúsculas e minúsculas.

## Encontrar e abrir

| Consulta | Resultado |
| --- | --- |
| `h:t:Light` | Objetos com luz na cena atual |
| `h:estado:filho -t:Camera` | Filhos sem componente de câmera |
| `h:nome:"Câmera principal"` | Objetos cujo nome contém a expressão |
| `p:t:Material ceramica` | Material_Cerâmica no projeto Prisma |
| `p:t:Model t:Texture2D` | Modelos ou texturas de todas as pastas do Projeto |
| `>skybox` | Ações de iluminação relacionadas ao céu |
| `c:Rigidbody` | Opções de corpo disponíveis para a seleção |

Use **Enter** ou dê duplo clique para executar a ação indicada no botão azul. Em objetos, ela enquadra a seleção na vista Cena. Para um script ela abre o editor de código. Os materiais são selecionados sem aplicação automática e os prefabs oferecem um menu de opções.

**Ctrl+Enter** só localiza o resultado. Uma cena aparece na pasta Cenas e permanece fechada. Um objeto é revelado na [Hierarquia](Hierarquia-Windows.md) sem mover a câmera. A opção só está disponível para objetos e itens do Projeto.

## Atalhos da janela

| Tecla | Ação |
| --- | --- |
| Tab ou Shift+Tab | Avançar ou voltar entre os grupos |
| Ctrl+1 até Ctrl+6 | Escolher Tudo, Hierarquia, Projeto, Comandos, Componentes ou Recentes |
| Ctrl+F | Selecionar o texto para iniciar outra busca |
| Page Up ou Page Down | Avançar por página de resultados |
| Ctrl+Home ou Ctrl+End | Ir ao primeiro ou último resultado |
| Esc | Fechar sem executar uma ação |

Os 24 itens recentes ficam na memória até trocar de projeto ou encerrar a sessão. Só aparecem os que ainda existem e podem ser usados no contexto atual. Para guardar uma consulta entre sessões, use a estrela do [painel Projeto](Painel-Projeto-Windows.md).

## Abrir espaço para editar

Dê duplo clique na aba **Cena**, **Jogo**, **Projeto**, **Console**, **Hierarquia**, **Inspetor** ou **Tutoriais** para ampliar o painel. A barra superior continua disponível. Use **Restaurar**, outro duplo clique no título ou **Shift+Espaço** para voltar à disposição anterior. O atalho amplia o painel sob o ponteiro. Ao escrever num campo de texto, use o duplo clique na aba.

Em uma área dividida, amplie **Jogo** para verificar uma [proporção de tela](Vista-Jogo-Windows.md). Ao restaurar, a divisão reaparece com a largura anterior. Para ocultar também as barras do editor, use **F11**. A maximização é temporária. Os arquivos de layout conservam a disposição dos painéis.

## Voltar à edição depois de jogar

Pressione **F5** para jogar. Durante a partida, use os controles da barra superior para pausar e avançar um quadro. **Esc** solta o mouse. **F5** encerra a sessão e restaura a aba Cena ou Jogo, o painel ampliado e a vista de tela cheia que estavam em uso antes de jogar. Se a compilação do script falhar, corrija os erros e tente novamente.

## Guardar uma disposição de painéis

Abra **Layout** na barra superior ou **Janela → Layouts**. Use as setas para comparar as prévias e **Enter** para aplicar uma delas. Há sete opções de fábrica. Para preparar duas vistas lado a lado, escolha **Cena e jogo em colunas**, ajuste a largura de cada uma pela divisória e selecione uma proporção na [vista Jogo](Vista-Jogo-Windows.md).

Clique em **Salvar atual…** e dê um nome à disposição. O editor guarda até 24 layouts pessoais no perfil local, em `Preferencias/Layouts.json`. Cada um registra as proporções e a visibilidade dos painéis, a divisão entre Cena e Jogo, o formato de tela, ajustes das ferramentas e a organização do painel Projeto. A opção **Usar ao iniciar o editor** também funciona com um layout de fábrica.

| Na janela de layouts | Ação |
| --- | --- |
| Ctrl+N | Salvar a área de trabalho atual com um novo nome |
| Ctrl+U | Substituir o layout pessoal selecionado pela área de trabalho atual |
| Ctrl+D | Marcar ou desmarcar a opção de usar esse layout ao iniciar |
| F2 | Renomear o layout pessoal selecionado |
| Delete | Solicitar a exclusão do layout pessoal selecionado |
| Esc | Cancelar a operação ou fechar a janela |

Para levar a disposição a outro computador, use **Exportar atual…**, copie o arquivo `.layout.json` e escolha **Carregar arquivo…** no destino. Salve o resultado na lista pessoal para voltar a ele nas próximas sessões.

## Escolher uma referência no Inspetor

Clique em um campo de objeto, material, modelo, textura ou áudio. A janela oferece os itens compatíveis com aquele campo. Digite parte do nome e use as setas para conferir o caminho e a prévia. Em um campo `GameObject`, o caminho ajuda a separar objetos com o mesmo nome sob pais diferentes.

Confirme com **Enter**, duplo clique ou o botão da janela. Use **Esc** para sair com a referência original. **Nenhum** remove um vínculo opcional. Em uma malha, **Local · manter aparência** desvincula o material compartilhado e conserva a aparência atual.

Para encontrar os objetos ligados ao item escolhido, use [Localizar referências na cena](Painel-Projeto-Windows.md). Revise os campos de cada objeto com o [filtro de componentes e o histórico do Inspetor](Componentes-Windows.md).
