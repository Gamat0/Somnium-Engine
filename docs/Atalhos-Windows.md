# Atalhos do Editor Windows

Abra **Editar → Atalhos de teclado**, escolha **Unity (Windows)** e clique em **Aplicar**. A Somnium continua sendo o perfil inicial. Para voltar, escolha **Somnium** e aplique. Cada perfil conserva suas próprias alterações, inclusive teclas removidas. **Cancelar** descarta todas as edições feitas na janela.

Antes de trocar, confira o rodapé. **Ctrl+Shift+1 recupera o conjunto 1 na Unity e grava o conjunto 1 no padrão Somnium.** Os perfis usam os mesmos conjuntos da cena. A troca do perfil por si só não grava nem apaga conjuntos.

## Teclas de fábrica

| Ação | Somnium | Unity (Windows) |
| --- | --- | --- |
| Recuperar conjunto | Ctrl+0 a 9 | Ctrl+Shift+0 a 9 |
| Guardar ou substituir conjunto | Ctrl+Shift+0 a 9 | Ctrl+Alt+0 a 9 |
| Cena, Jogo, Inspetor, Hierarquia, Projeto | Sem tecla | Ctrl+1 a 5, nessa ordem |
| Console | Sem tecla | Ctrl+Shift+C |
| Jogar ou parar | F5 ou Ctrl+P | Ctrl+P ou F5 |
| Pausar ou continuar | Ctrl+Shift+P | Ctrl+Shift+P |
| Avançar um quadro e ficar em pausa | Ctrl+Alt+P | Ctrl+Alt+P |
| Inverter seleção | Sem tecla | Ctrl+I |
| Limpar seleção | Sem tecla | Shift+D |
| Selecionar filhos | Sem tecla | Shift+C |
| Selecionar raiz do prefab | Sem tecla | Ctrl+Shift+R |
| Seleção anterior e próxima | Sem tecla | Ctrl+Shift+[ e Ctrl+Shift+] |
| Ocultar ou revelar | H na Hierarquia | H |
| Entrar ou sair do isolamento | Shift+H na Hierarquia | Shift+H |
| Bloquear ou desbloquear o ramo | Sem tecla | L |
| Criar objeto vazio | Sem tecla | Ctrl+Shift+N |
| Criar filho vazio | Ctrl+Shift+N na Hierarquia | Alt+Shift+N |
| Criar pai vazio | Ctrl+Shift+G | Ctrl+Shift+G |

Use **Editar** para as seleções e o menu de objetos para criação, visibilidade e bloqueio. A busca rápida (Ctrl+K) aceita, por exemplo, `>invert selection`. Para personalizar, dê dois cliques no comando e pressione a combinação desejada. Quando há conflito, o editor identifica o outro comando e pede confirmação antes de trocar as duas teclas. Se o primeiro comando estava sem tecla, a troca deixa o outro sem tecla. **Restaurar perfil** afeta apenas o perfil selecionado.

## Alcance e reversão

- Inverter usa as linhas da Hierarquia como Ctrl+A, respeitando a pesquisa e os ramos recolhidos. Selecionar filhos mantém os pais selecionados e inclui todos os descendentes. Selecionar raiz reúne as instâncias mais próximas, uma vez cada. Sem instâncias, a seleção permanece.
- Anterior e próxima usam o histórico do Inspetor na cena atual, ignoram materiais e requerem o Inspetor destravado. Ctrl+Z desfaz cada mudança de seleção em um passo. Ctrl+Y refaz.
- H e Shift+H atuam na vista do editor. Sair do isolamento recupera a visibilidade anterior. **L usa o cadeado da Somnium** e grava o bloqueio de seleção pela vista e de transformação no projeto. Se parte do ramo estiver bloqueada, L bloqueia o conjunto inteiro. Ctrl+Z restaura os estados individuais. Os objetos continuam disponíveis na Hierarquia.
- Criar vazio respeita o pai padrão da Somnium. Criar filho requer um único objeto selecionado. Desfaça a criação com Ctrl+Z.
- O perfil cobre os comandos da tabela e mantém Ctrl+B para favoritos de câmera. Não atribui uma tecla a compilar e executar o jogo. Os colchetes dependem do layout físico do teclado. A depuração do Inspetor mantém prioridade para copiar com Ctrl+Shift+C.
- Os comandos de edição não operam durante a partida. Campos de texto e navegação da câmera têm prioridade sobre os atalhos de seleção.

As preferências ficam em `Preferencias/Atalhos.json` na pasta de documentos da Somnium. O arquivo anterior continua válido. O perfil Unity grava as diferenças com o prefixo `unity:` e usa `$unity` para indicar que está ativo. Editores antigos podem descartar esses campos ao salvar.

Consulte também o [gerenciador de atalhos da Unity](https://docs.unity.com/en-us/engine/6000.0/manual/unity-editor/editor-navigating-managing/shortcuts-manager). O perfil da Somnium cobre os comandos da tabela e mantém as preferências locais de cada aplicativo separadas.
