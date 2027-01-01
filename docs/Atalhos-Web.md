# Atalhos e conjuntos de seleção na Web

Abra **Editar → Atalhos e conjuntos de seleção**. O botão **Unity** ativa o perfil de migração. O botão **Somnium** restaura o padrão. A escolha vale para o editor neste navegador e deixa intactos o projeto, o jogo exportado e os grupos guardados.

| Ação | Somnium | Unity |
|---|---|---|
| Abrir Cena ou Jogo | Ctrl+1 ou Ctrl+2 | Ctrl+1 ou Ctrl+2 |
| Abrir Projeto | Ctrl+3 | Ctrl+5 |
| Abrir Console | Ctrl+4 | Ctrl+Shift+C |
| Abrir Inspetor ou Hierarquia | Menu Janela | Ctrl+3 ou Ctrl+4 |
| Abrir editor C# | Ctrl+5 | Menu Janela |
| Importar arquivos | Ctrl+I | Menu Recursos |
| Criar script C# | Ctrl+Shift+N | Menu Recursos |
| Criar vazio ou filho vazio | Menu Objeto | Ctrl+Shift+N ou Alt+Shift+N |
| Inverter ou limpar seleção | Editar → Seleção | Ctrl+I ou Shift+D |
| Selecionar ramo ou raiz de prefab | Editar → Seleção | Shift+C ou Ctrl+Shift+R |
| Ocultar ou isolar | Editar → Seleção | H ou Shift+H |
| Alternar o cadeado do ramo | Editar → Seleção | L |
| Guardar um grupo de 0 a 9 | Botão Guardar | Ctrl+Alt+número |
| Recuperar um grupo | Botão Recuperar | Ctrl+Shift+número |

**F** enquadra e **Shift+F** [acompanha a seleção](Seguir-selecao-Web.md). **Ctrl+P** entra ou sai de Jogo, **Ctrl+Shift+P** alterna a pausa e **Ctrl+Alt+P** avança um quadro. Campos de texto têm prioridade de digitação. Alguns navegadores reservam comandos para trocar de aba, abrir ferramentas ou recarregar a página. Use os menus se o navegador interceptar a combinação.

## Um grupo para cada parte da cena

Selecione objetos com Ctrl ou Shift na Hierarquia. Guarde o conjunto no painel e selecione outro objeto. Ao recuperar, confira a ordem, o objeto principal e a âncora usada para ampliar a seleção com Shift. **Ctrl+Z** desfaz a recuperação em um passo. Se um objeto deixou de existir, o editor informa a ausência e recupera os demais. Uma posição vazia mantém a seleção atual.

Cada cena em cada projeto tem dez posições no armazenamento local. Substituir ou remover pede confirmação. Remover um conjunto mantém os objetos da cena. Se apagar os dados locais do navegador, os conjuntos deixam de estar disponíveis. Eles não são incluídos no arquivo compartilhado com outra pessoa.

## Controle da vista

Ocultar e isolar só mudam a vista Cena. Para sair do isolamento, repita **Shift+H** ou clique no olho na barra da Cena. A visibilidade anterior volta mesmo se a seleção já mudou. O cadeado do ramo, por outro lado, é uma edição do projeto que impede pegar ou mover os objetos na vista. Desfaça com **Ctrl+Z**.

Na Web, inverter considera os objetos da cena. Ctrl+A com foco na Hierarquia mantém a seleção das linhas visíveis. Os [atalhos do editor Windows](Atalhos-Windows.md) também aceitam personalização por comando.
