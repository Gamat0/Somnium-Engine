# Pilha de câmeras

Uma câmera **Base** desenha o cenário. As câmeras de **Sobreposição** desenham outros objetos sobre a mesma imagem, na ordem da lista. Essa composição permite, por exemplo, dar à ferramenta de um personagem um campo de visão próprio enquanto o horizonte permanece estável.

Para ajustar a lente, os planos de corte ou salvar a composição em PNG no Windows, consulte [Câmera no Inspetor](Camera-Windows.md).

## Crie uma sobreposição no Windows ou na Web

1. Abra uma **Cena 3D** e coloque no campo de visão um objeto para o cenário e outro para a ferramenta. Na Hierarquia, selecione a ferramenta. No alto do Inspetor, escolha **Camada 1** no campo **Camada**. Mantenha o cenário na camada **Padrão**.
2. Selecione **Câmera principal**. No componente **Câmera**, mantenha **Tipo de câmera** em **Base**. Abra **Camadas visíveis** e desmarque **Camada 1**. A ferramenta deve desaparecer da visão do jogo.
3. Clique em **Nova sobreposição**. A Somnium acrescenta a câmera à pilha, coloca-a como filha da Base e a seleciona. A nova câmera começa alinhada, com a mesma projeção e sem camadas visíveis. Marque apenas **Camada 1** em **Camadas visíveis**.
4. Confira a composição na visão do jogo. Ajuste o campo de visão da câmera filha e observe a ferramenta. Use o botão com o nome da Base para voltar à pilha. A navegação livre na Cena continua independente.

A Web também permite digitar a **Máscara visível**. O valor `0` oculta todas as camadas, `1` mostra só a Padrão, `2` mostra só a Camada 1 e `65533` mostra tudo exceto a Camada 1.

## Escolha a ordem e a profundidade

- Para reutilizar uma câmera, mude seu tipo para **Sobreposição**, selecione a Base e use **Adicionar à pilha…**. Cada Base aceita até oito sobreposições distintas da própria cena. Uma sobreposição pode participar de várias Bases.
- A lista é desenhada de cima para baixo. As setas mudam a ordem. Clique no nome para selecionar a câmera ou em **×** para retirar apenas o vínculo.
- **Limpar profundidade** vem marcado. A câmera conserva a cor acumulada e recomeça o teste de profundidade. Desmarque a opção quando um objeto já desenhado deva ocultar os seguintes. Para uma oclusão coerente, alinhe as câmeras e use a mesma projeção e os mesmos planos de corte.
- Cada câmera tem máscara, recorte e sombras próprios. A Base define o fundo e o pós-processamento da composição. Os [passes de tela](Passes-de-tela.md) da Base recebem a imagem composta. A interface do jogo é desenhada depois dos efeitos.

## Ative câmeras e troque a principal

No Windows, use a caixa do cabeçalho **Câmera**. Na Web, use **Câmera ativa**. A opção mantém os outros componentes do objeto em funcionamento. Uma câmera desativada continua na lista e pode ser reativada na mesma posição. Desativar um objeto também inativa seus descendentes.

Se a principal ficar inativa, a primeira Base ativa disponível assume a imagem até a principal voltar. Mantenha ao menos uma Base ativa para jogar. Para trocar a principal de forma permanente, selecione outra Base e clique em **Usar como câmera principal** no Windows ou **Usar como principal** na Web.

Para converter a antiga principal em sobreposição, escolha outra principal e esvazie a pilha antiga. Converter uma sobreposição em Base a retira das pilhas que a utilizavam. Projetos anteriores abrem com as câmeras ativas do tipo Base por padrão.

## Cópias e prefabs

Com a Base selecionada na Hierarquia, use **Ctrl+D** para duplicar ou **Ctrl+C** e **Ctrl+V** para copiar e colar. As referências às câmeras filhas acompanham as cópias. Para transportar a pilha inteira entre cenas ou guardá-la em um prefab, inclua as sobreposições no ramo da Base. A definição do prefab guarda apenas vínculos internos. Sobreposições externas da instância ficam na cena de origem.

**Ctrl+Z** desfaz uma edição e **Ctrl+Y** a refaz. Excluir uma sobreposição pela Hierarquia limpa os vínculos que apontavam para ela. Desfazer restaura a câmera e sua posição nas pilhas.
