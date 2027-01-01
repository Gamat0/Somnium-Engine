# Jardim das Marés

Ajude Cora a devolver a luz ao farol. A fase tem sete ilhas, cinco pérolas e duas bandeiras de retorno. Use **A e D** ou **← e →** para caminhar e **Espaço** para saltar.

Saia do centro de cada ilha com um salto para a direita. Solte a direção ao passar sobre a pérola. As bandeiras brilham quando Cora chega à terceira e à quinta ilha. Se cair no mar, ela volta à última bandeira visitada e mantém o que já recolheu. É possível voltar para buscar pérolas esquecidas. Quando a luz acender, entre pela porta na base do farol.

## Experimentos no editor

- **Mude um salto.** Selecione uma ilha pela raiz. A origem corresponde à superfície onde Cora pisa. A rocha acompanha a raiz. Mova também a pérola e o retorno da ilha, pois os sensores têm corpos físicos independentes.
- **Crie uma coleta extra.** Insira o prefab **Pérola** e coloque a raiz cerca de uma unidade acima da grama. O filho **Nácar** flutua em torno desse ponto. No componente **Farol**, aumente `meta` para 6. O placar acompanha o valor.
- **Ajuste o salto.** Em **Cora**, use o mesmo valor para o salto do controlador e `impulso` de **Travessia**. Experimente alterar `antecipacao` e `toleranciaNaBorda` para mudar o intervalo em que o jogo aceita Espaço antes do pouso ou depois de sair da plataforma.
- **Ajuste a profundidade.** Em **Câmera principal**, altere `paralaxe` no componente **Panorama**. Com 0, as ilhas distantes acompanham o céu. Com 1, elas passam na mesma velocidade que a costa. Ao prolongar a rota, reposicione o limite leste, o farol e as ilhas. Amplie a faixa de água e a imagem da enseada para cobrir todo o novo movimento de câmera.
- **Traduza o jogo.** Os textos em português e inglês ficam na tabela de idiomas. Preserve os campos `{score}`, `{meta}` e `{faltam}`.

## Arquivos do modelo

As imagens já estão incorporadas ao projeto criado no Hub. No código-fonte do motor, o comando `node art/tides/draw.mjs` regenera os PNGs a partir de formas vetoriais. A montagem está em `editor/tides.ts`, e os três componentes C# ficam em `art/tides/`.

O teste em `tests/tides.ts` percorre a fase pelas entradas do teclado. Em uma partida, Cora cai após a segunda pérola e chega ao farol com as cinco. Na seguinte, ela passa por cima da terceira pérola, recebe o aviso no farol, volta para recolhê-la e completa o percurso.
