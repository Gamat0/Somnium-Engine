# Matrizes da câmera em C#

A Somnium usa vetores coluna e trata `-Z` como a frente da câmera. No espaço de recorte, divida por `w` para obter as coordenadas normalizadas. Os limites horizontais e verticais vão de `-1` a `1`. A profundidade segue a convenção do Direct3D e vai de `0` no plano próximo até `1` no distante.

| Propriedade de `Camera` | Resultado |
| --- | --- |
| `worldToCameraMatrix` | Transforma o mundo para o espaço da câmera. Um ponto à frente tem Z negativo. |
| `cameraToWorldMatrix` | Faz a transformação inversa, usando posição e orientação mundiais. |
| `projectionMatrix` | Projeta a câmera em perspectiva ou ortográfica conforme a lente e a proporção do projeto. |
| `nonJitteredProjectionMatrix` | Coincide com a projeção atual porque a Somnium não aplica deslocamento temporal. |
| `cullingMatrix` | Equivale a `projectionMatrix * worldToCameraMatrix`. |

As cinco propriedades são somente leitura. A escala de um ancestral pode deslocar o pivô dentro da hierarquia. O tamanho da lente depende da projeção e não herda a escala do objeto.

## Testar uma caixa do mundo

O exemplo reaproveita o vetor de planos entre os quadros. Se houver muitas caixas, preencha o vetor uma vez por câmera e faça as consultas no mesmo quadro.

```csharp
using UnityEngine;

public class ConsultaDeVisibilidade : MonoBehaviour
{
    readonly Plane[] planos = new Plane[6];

    public bool Intersecta(Camera camera, Bounds caixa)
    {
        GeometryUtility.CalculateFrustumPlanes(camera.cullingMatrix, planos);
        return GeometryUtility.TestPlanesAABB(planos, caixa);
    }
}
```

A sobrecarga `CalculateFrustumPlanes(matriz)` cria e devolve um vetor de seis planos. A versão com vetor de destino exige exatamente seis posições. A ordem é esquerda, direita, inferior, superior, próximo e distante. As normais apontam para dentro. A caixa pode passar no teste e ainda estar oculta por outro objeto ou fora da máscara de camadas.

Use `CalculateFrustumPlanes(camera, planos)` quando precisar da maior precisão nos cortes de uma câmera com alcance muito longo. A versão que recebe a câmera usa diretamente os valores da lente. Em uma matriz de precisão simples, o plano distante pode perder precisão ou tender ao infinito quando a razão entre os cortes é muito grande.

## Comparar coordenadas com o viewport

Para um ponto à frente, `camera.cullingMatrix.MultiplyPoint(ponto)` já divide por `w`. Converta X e Y ao intervalo do viewport com `(valor + 1) * 0.5f`. O Z de `WorldToViewportPoint` é uma distância em unidades do mundo. O Z projetado é uma profundidade normalizada, não linear em perspectiva.

`Camera.CalculateFrustumCorners` aceita uma área normalizada e `Camera.MonoOrStereoscopicEye.Mono`. Os quatro vetores locais vêm em ordem inferior esquerdo, superior esquerdo, superior direito e inferior direito. Para medir a seção física de uma câmera ortográfica em uma distância escolhida, use `ViewportToWorldPoint`. Em uma câmera ortográfica, os vetores de `CalculateFrustumCorners` variam com a distância `z`, enquanto a altura visível permanece constante.

Os testes em `tests/camera-stack-api.ts` verificam a projeção de câmeras em hierarquias, planos de recorte e cantos de uma parte da viewport.
