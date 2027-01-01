# Luzes locais de sprites no Direct3D 12

Um sprite com `mesh.spriteLit = true` recebe a soma das luzes globais e locais de sua camada. O shader calcula essa soma em RGB linear em cada pixel e multiplica a cor da textura e do sprite, preservando o alfa. Sem fontes aplicáveis, a parcela iluminada fica preta. Desligar a iluminação da vista ou visualizar o albedo exibe a cor original.

## Exemplo de fonte

```json
{
  "id": "luz-do-barco",
  "position": [3.7, -1.2, 1],
  "rotation": [0, 0, 0],
  "light": {
    "type": "spot2d",
    "color": "#ffbc6b",
    "power": 1.6,
    "range": 2.8,
    "innerRadius": 0.4,
    "outerAngle2D": 360,
    "innerAngle2D": 360,
    "falloff2D": 0.5,
    "spriteLayers": [1]
  }
}
```

- O centro usa XY mundial. A direção parte de +Y local e acompanha a rotação do objeto e dos pais. A escala da hierarquia transforma a posição, mantendo os raios em unidades do mundo. Z não afeta a distância.
- O raio externo padrão é 5 e o interno é 0. Até o raio interno a contribuição é plena. Na faixa seguinte, `t = clamp((externo − distância) / (externo − interno), 0, 1)`. O peso é `t ^ (2 ^ (1 − 2 × falloff2D))`. Em 0,5 a queda é linear. Raios iguais produzem corte seco. No raio externo e além dele a contribuição é zero.
- Os ângulos representam a abertura total em graus. Os dois valem 360 por padrão. O ângulo interno fica limitado ao externo. A transição entre as meias aberturas é linear em ângulo e se multiplica pelo peso radial. Valores iguais produzem borda nítida. Abertura externa zero apaga a fonte e 360 forma um círculo.
- A câmera filtra os objetos receptores por camada de renderização. A iluminação 2D usa os IDs de ordenação de 32 bits em `spriteLayers`. Omitir a lista inclui todas as camadas. Uma lista vazia exclui todas. Repetir um ID não duplica a energia. Uma fonte desativada, oculta ou com ancestral inativo fica de fora.

## Limites e integração

Cada camada desenhada usa as primeiras oito fontes locais ativas com energia, raio e abertura positivos aplicáveis ao ID, na ordem da cena. Fontes sem restrição de camada disputam as mesmas vagas. A distância até o centro do sprite não participa da seleção. Uma luz fora da região visível ainda pode ocupar vaga. A soma global é independente desse limite. O recurso não projeta sombras 2D nem adiciona luz a malhas 3D.

O código de [seleção das luzes](../managed/windows/Rendering/SpriteLights.cs) reaproveita as listas por câmera e a faixa por camada. A DLL copia registros de 64 bytes após as fontes 3D no mesmo buffer de envio. A grade 3D continua indexando apenas suas próprias luzes. O novo ponto de entrada é `sg_sprite_lights`. Os tamanhos de `SGDraw` e `SGFrame` permanecem inalterados. Distribua o aplicativo, `Somnium.Graphics.dll` e [Scene.hlsl](../shaders/d3d12/Scene.hlsl) da mesma revisão.

Para integrar na raiz do projeto, execute `npm.cmd run test:d3d12` para reconstruir a DLL e testar os shaders. Com a biblioteca de exemplos disponível em `build/d3d12/Library`, execute `node tests/windows-viewport.mjs` e `node tests/windows-viewport.mjs --warp`. A reconstrução normal do editor inclui os arquivos de `managed/windows/Rendering`.

## Verificação por pixels

Os [testes da janela de cena](../tests/windows-viewport/SpriteLightChecks.cs) usam uma placa de 601 × 301 pixels e a cena Cais de 1152 × 648. Na placa, o vermelho esperado no centro, na metade do raio e fora dele é 255, 188 e 0 em sRGB. A penumbra a 45° entre meias aberturas de 30° e 60° também produz 188, com tolerância de dois níveis. Uma caixa sob cinco luzes 3D manteve RGB (0, 23, 0) ao remover a tabela 2D.

No Cais, a luz global da baía está em 25%. A mesma textura inclui o barco e a região próxima ao píer. As leituras abaixo somam os três canais sRGB no ponto de controle de cada região.

| Adaptador e região | Sem luz local | Luz no barco | Luz no píer |
|---|---:|---:|---:|
| Radeon RX 570, vela | 255 | 607 | 255 |
| Radeon RX 570, píer | 165 | 165 | 396 |
| WARP, vela | 255 | 607 | 255 |
| WARP, píer | 166 | 166 | 396 |

As capturas `cais-local-antes.png`, `cais-local.png` e `local2d-*.png` ficam na pasta de trabalho do teste. Os valores são medições locais. A suíte verifica separadamente as outras camadas, a máscara da câmera, a hierarquia, o alfa e a ordem das fontes.

## Transparência no WebGL

Em navegadores com `EXT_color_buffer_float`, a Somnium usa um alvo de cor de meia precisão quando um sprite iluminado tem material transparente. A pilha de câmeras mistura as camadas em luz linear e converte o resultado para sRGB na saída. Essa etapa evita halos escuros nas bordas semitransparentes. Se o navegador não oferecer o alvo de ponto flutuante, a renderização direta continua disponível e as cores das transparências podem diferir das do Windows.

Para comparar as saídas, compile o editor Windows e a Web e execute estes comandos na raiz com uma pasta de resultados nova.

```sh
node scripts/windows-checks.mjs --only=viewport,viewport-warp --output=reports/comparacao-cais
node tests/sprite-parity.mjs reports/comparacao-cais
```

O ensaio compara o centro de cada um dos 82.944 texels da arte com todas as luzes acesas e com o luar e as lanternas reduzidos. A resolução de saída é 1152 × 648. Em cada ponto, vale a maior diferença absoluta entre os três canais de 8 bits. O teste exige o percentil 99 até 1 e a diferença máxima até 2.

No teste local com o Edge, a Radeon RX 570 e o WARP, a composição linear reduziu o desvio máximo de 65 para 1 com todas as luzes e de 18 para 1 na segunda configuração. Esses números valem para as amostras do Cais e não medem a velocidade da GPU.
