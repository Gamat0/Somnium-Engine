# Malhas de colisão 3D

Use uma malha de triângulos para representar pisos com aberturas, degraus, rampas, paredes e tetos fixos. A forma acompanha a transformação do objeto. Uma esfera menor que o vão pode atravessá-lo. Uma caixa mais larga pode se apoiar nas duas bordas.

## Configuração no projeto

No Editor Windows, use **Adicionar componente** e escolha **Malha estática**. O [guia de autoria](Editar-Colisores-de-Malha-Windows.md) explica a geração, a atualização e a remoção da cópia física.

Na cena 3D, escolha uma entidade na raiz com corpo estático. Acrescente o campo `triangleMesh` ao componente `collider`. O trecho abaixo é apenas o novo campo, para um piso com duas placas separadas por um vão de duas unidades.

```json
{
  "triangleMesh": {
    "vertices": [
      [-4, 0, -3],
      [-1, 0, -3],
      [-1, 0, 3],
      [-4, 0, 3],
      [1, 0, -3],
      [4, 0, -3],
      [4, 0, 3],
      [1, 0, 3]
    ],
    "indices": [0, 1, 2, 0, 2, 3, 4, 5, 6, 4, 6, 7]
  }
}
```

- Cada vértice contém X, Y e Z locais. Cada grupo de três índices forma uma face. Os índices começam em zero. São aceitos de 3 a 65.536 vértices e até 393.216 índices, equivalentes a 131.072 faces.
- A escala do objeto multiplica os vértices. O centro local do colisor (`offset`) desloca o resultado em unidades físicas. A rotação e a posição do objeto transformam o conjunto para o mundo. Isso permite escala desigual e espelhamento.
- Com esse campo presente, os triângulos substituem a primitiva na simulação. O tamanho (`size`) não multiplica os vértices. A malha visual continua independente da física.
- Os dois lados da superfície participam dos contatos. Triângulos com área nula são ignorados. Um volume fechado mantém o interior vazio.
- Para alterar a geometria por código, substitua as listas editadas por novas listas. A árvore de caixas usada nas buscas reutiliza a mesma geometria enquanto as referências, contagens e transformação permanecerem iguais.

## Verificação rápida

1. Coloque o piso acima na origem, com escala unitária, sem rotação nem deslocamento. Deixe o gatilho desligado.
2. Solte uma esfera dinâmica de diâmetro 1 em `[0, 3, 0]`. Ela passa pela abertura central. Reinicie em `[2, 3, 0]` e confira o repouso perto de Y = 0,5 com restituição zero.
3. Repita em `[0.7, 3, 0]`. O primeiro toque ocorre na borda da placa direita, perto de Y = 0,4. A reação tem componente lateral na direção do vão.
4. Ative o gatilho no piso e repita sobre a placa. O par gera entrada e saída sem impedir a queda. Cruzar dois triângulos da mesma placa mantém um único par de entidades.

## Contatos e limites

A simulação testa caixas orientadas, esferas e cápsulas contra cada triângulo candidato. Respeita camadas, máscaras, pares ignorados, travas e materiais de contato. O ponto de aplicação do impulso permite que uma caixa inclinada tombe ao tocar o chão. Só uma normal com componente Y acima de 0,65 conta como apoio para `grounded`.

Para objetos que giram rapidamente, habilite colisão contínua no corpo em movimento. A varredura acompanha a translação do centro de massa e o arco de rotação, inclusive com pivô deslocado. Sem essa opção, a translação pura ainda usa varredura, mas uma rotação que muda a pose restringe o teste à posição e orientação finais.

A malha deve permanecer estática, em 3D e sem terreno sólido no mesmo objeto. Não há colisão entre duas malhas trianguladas, simulação de deformação ou varredura do deslocamento da própria malha. Mudar a posição da superfície atualiza sua geometria para o próximo teste.

O resolvedor reúne apoios coplanares e mantém normais distintas em quinas. Um apoio no início do passo permite deslizamento e mais um encontro. Um novo impacto encerra o arco desse passo. A varredura usa até 256 avanços por triângulo. Contatos múltiplos complexos e sequências de rebotes no mesmo passo são aproximações.

## Terreno e malha no mesmo percurso

O corpo pode cruzar uma ponte feita com uma malha e o relevo abaixo dela durante o mesmo passo. A Somnium compara os instantes de contato antes de aplicar o impulso. Se a ponte interceptar a queda, o terreno abaixo dela não recebe o evento. Se a esfera passar por um vão da ponte, ela pode alcançar o terreno. A comparação também considera o giro quando a colisão contínua está ligada.

- As duas faces da malha podem bloquear o corpo. No relevo, a face inferior continua aberta e os buracos permanecem livres.
- Um gatilho atravessado antes do primeiro obstáculo registra a passagem. Um gatilho encoberto pelo obstáculo só recebe o evento se o corpo realmente o alcançar.
- Se uma parede e o chão forem atingidos juntos, os dois contatos conservam suas normais. Um apoio no início do passo pode mudar o movimento antes do segundo encontro.

Essa ordem temporal cobre as malhas estáticas e o terreno. O núcleo calcula as colisões entre primitivas antes de testar essas superfícies. Por isso, uma primitiva, um terreno e uma malha no mesmo passo ainda podem produzir uma aproximação da ordem global.

Os testes automatizados ficam em [tests/mesh-contact.ts](../tests/mesh-contact.ts) e [tests/mixed-surfaces.ts](../tests/mixed-surfaces.ts).
