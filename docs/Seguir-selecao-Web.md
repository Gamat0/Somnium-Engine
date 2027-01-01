# Seguir seleção na Cena Web

Selecione um objeto na Hierarquia e pressione **Shift+F** ou use **Objeto → Seguir seleção**. A Cena enquadra o objeto e passa a acompanhar seu pivô no espaço mundial. Se o objeto for filho, o movimento do pai também conta. Com vários objetos selecionados, a câmera acompanha a média das posições dos pivôs.

Experimente alterar **Posição X** no Inspetor. A câmera acompanha a mudança sem girar nem ajustar o zoom a cada quadro. O aviso **Acompanhando seleção** fica na parte inferior da Cena. O modo funciona em 2D, em perspectiva e em projeção ortográfica.

- **Shift+F** novamente solta a câmera no ponto atual. **F** solta e enquadra a seleção uma vez.
- A navegação manual, a mudança de projeção, a restauração da vista ou uma mudança da seleção encerram o acompanhamento. Ocultar ou excluir o alvo também o encerra.
- Para observar a simulação, escolha o layout **Cena e jogo**, inicie o jogo e pressione **Shift+F** com o foco na Cena. Ao parar, a vista anterior retorna. Um acompanhamento iniciado durante o jogo termina junto com ele.

O comando afeta apenas a vista de trabalho. A câmera do jogo, os dados do projeto e o histórico permanecem intactos. Para conferir o comportamento no navegador, execute `node tests/web-follow.mjs` após compilar a edição Web.
