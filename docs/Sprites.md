# Folhas de sprites

Uma folha reúne vários quadros de mesmo tamanho em uma imagem. Você pode usar essa imagem em vários sprites e escolher animações diferentes para cada objeto.

## Crie uma animação

1. Em **Projeto → Recursos**, importe a imagem. Dê dois cliques nela para criar um sprite na cena.
2. Selecione o objeto e abra **Aparência → Editar quadros**. Para um sprite sem imagem, escolha primeiro um **Recurso**.
3. Defina **Colunas** e **Linhas**. Confira a grade sobre a imagem. A ordem começa no canto superior esquerdo e avança da esquerda para a direita, linha por linha.
4. Arraste do primeiro ao último quadro do movimento. Também é possível digitar **Quadro inicial** e **Quadro final**. A seleção inclui as duas pontas.
5. Ajuste **Quadros por segundo**. A prévia à direita permite pausar e avançar um quadro por vez. Clique em **Aplicar** para salvar o recorte. **Cancelar** descarta as mudanças.

Em uma imagem de três colunas e duas linhas, selecione do quadro 2 ao 5 para experimentar os quatro modos.

| Repetir | Ida e volta | Sequência |
| --- | --- | --- |
| Sim | Não | 2, 3, 4, 5, 2, 3… |
| Não | Não | 2, 3, 4 e para no 5 |
| Sim | Sim | 2, 3, 4, 5, 4, 3, 2, 3… |
| Não | Sim | 2, 3, 4, 5, 4, 3 e para no 2 |

Com zero quadros por segundo, a animação mantém o primeiro quadro do intervalo. Para escolher uma pose, selecione **Quadro fixo**, clique na célula e aplique. Para voltar à textura original, clique em **Imagem inteira** e depois em **Aplicar**. Uma única ação de **Ctrl + Z** desfaz a aplicação.

A grade usa a imagem inteira, sem margens ou espaços entre as células. Prefira dimensões divisíveis pelo número de colunas e linhas. A escala do objeto na cena continua sob seu controle. Para preservar as proporções, use a relação entre largura e altura de uma célula.

Projetos anteriores que usam **Quadros** e **Quadros/s** continuam funcionando como uma única linha. A divisão antiga é usada ao abrir o editor. Os novos dados ficam em `mesh.sheet` no arquivo `.somnium`, com índices a partir de zero. A tela numera os quadros a partir de 1.

Após compilar o editor, execute `node tests/sprites.mjs` para testar a seleção, a reprodução e dois recortes independentes da mesma textura.
