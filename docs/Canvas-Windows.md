# Editar a interface do jogo no Windows

Abra **Ferramentas > Interface do jogo…** ou selecione o componente de interface no inspetor. A janela **Canvas** mostra a câmera de jogo e as camadas de interface da cena. A captura da câmera é estática. As camadas usam o mesmo desenho do jogo em execução. Os marcadores de texto entre chaves permanecem visíveis até iniciar a simulação.

## Montar uma tela

1. No painel esquerdo, adicione texto, botão, barra ou imagem. Para usar um arquivo novo, importe-o primeiro por **Recursos > Importar arquivo…**.
2. Arraste o elemento para posicioná-lo. Puxe uma das oito alças para redimensionar. **Shift** em um canto preserva a proporção.
3. No inspetor, **X** e **Y** indicam o centro do elemento a partir do canto superior esquerdo. **L** e **A** são a largura e a altura. Os valores no editor estão em pixels da resolução do projeto. O arquivo guarda percentuais, como o jogo espera.
4. Edite conteúdo, fonte, alinhamento, cores e opacidade do fundo. A barra aceita valores de 0 a 100 ou um marcador de variável. Para um botão, configure a ação de clique nas regras ou scripts do objeto.
5. Clique em **Prévia** para ocultar grade e alças. **Cena** alterna entre o fundo da câmera e o padrão de transparência.
6. Clique em **Aplicar** ou use **Ctrl + Enter**. Todas as alterações dessa janela entram juntas no histórico principal. Salve o projeto para mantê-las em disco.

## Organizar camadas

Na lista à esquerda, a primeira camada fica à frente. **Trazer** e **Enviar** mudam um nível. **Topo** e **Fundo** movem a camada para um extremo. A ordem de desenho acompanha a ordem das entidades na cena. As entidades sem interface mantêm seus lugares.

**Tirar UI** remove o componente de interface de um objeto existente e preserva seus demais componentes. **Duplicar** cria um novo objeto apenas com a interface copiada. Uma camada bloqueada continua visível e protegida. Objetos inativos aparecem na lista e ficam fora da prévia.

Com um elemento selecionado, os comandos de alinhamento usam a tela inteira. Com vários, usam os limites do grupo. A distribuição iguala o intervalo entre os centros de pelo menos três elementos. As guias aproximam bordas e centros de outros elementos ou da tela. Ativar o encaixe dá prioridade à grade.

| Controle | Ação |
| --- | --- |
| Ctrl ou Shift + clique | Alternar elemento na seleção |
| Ctrl + A ou Ctrl + D | Selecionar tudo ou duplicar o elemento atual |
| Setas | Mover um pixel ou um passo da grade com encaixe ligado |
| Shift + setas | Mover dez pixels |
| Ctrl durante o arraste | Suspender encaixe e guias |
| Page Up ou Page Down | Trazer ou enviar uma camada |
| Delete | Retirar os componentes selecionados |
| G ou S | Alternar grade ou encaixe |
| Roda ou botão central | Aproximar ou deslocar a área de edição |
| F ou Espaço | Enquadrar ou alternar a prévia |
| Ctrl + Z ou Ctrl + Y | Desfazer ou refazer na janela |
| Esc | Cancelar o gesto atual, sair da prévia ou fechar descartando alterações |

Depois de gerar a versão nativa, execute `node tests/windows-viewport.mjs --canvas-only`. Acrescente `--warp` para usar renderização por software. Os testes capturam as seis cenas dos cinco jogos e verificam seleção, edição, alinhamento, dimensionamento, ordem, histórico, preservação de componentes e validação do projeto.
