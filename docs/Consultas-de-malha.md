# Consultas em malhas e terrenos

Use um raio para localizar o piso sob uma personagem, uma esfera para medir a folga de uma borda ou uma caixa orientada para testar a passagem de uma carga. Em cenas 3D, essas consultas usam os triângulos do [colisor estático](Malhas-de-Colisao-Windows.md) e a superfície do [terreno sólido](Terreno-e-Mapas.md). Um raio que atravessa uma abertura pode alcançar o próximo objeto.

## Localizar uma face

Adicione este script a um objeto acima do piso e execute a cena. O código mede até dez unidades para baixo e ignora gatilhos. A posição e a normal vêm em coordenadas mundiais.

```csharp
using Somnium;

public class MedirPiso : SomniumBehaviour
{
    void Start()
    {
        if (!Physics.Raycast(transform.position, Vector3.down, out var hit,
            10, Physics.AllLayers, QueryTriggerInteraction.Ignore))
        {
            Debug.Log("Sem piso no alcance");
            return;
        }

        Debug.Log(hit.gameObject.name + " a " + hit.distance);
        if (hit.collider is MeshCollider)
        {
            Debug.Log("Face " + hit.triangleIndex);
            Debug.Log(hit.barycentricCoordinate);
        }
        if (hit.collider is TerrainCollider)
            Debug.Log(hit.normal);
    }
}
```

Para uma malha, `triangleIndex` começa em zero e identifica a tripla de índices na ordem salva. As coordenadas baricêntricas são os pesos dos três vértices dessa tripla. Somam um e permitem reconstruir o ponto de contato. Faces degeneradas são descartadas sem renumerar as demais. Uma primitiva ou uma consulta sem acerto devolve índice −1 e vetor zero. Para o terreno, os índices seguem as faces geradas a partir da grade atual e podem mudar depois de abrir uma célula.

## Frente, verso e filtros

A ordem dos vértices define a frente da face. Por padrão os raios e as varreduras ignoram o verso. Para consultá-lo, guarde o valor de `Physics.queriesHitBackfaces`, ligue a opção durante a consulta e restaure o valor anterior. A normal da face permanece orientada pela malha. A opção pertence à partida e não altera os contatos da simulação. As sobreposições testam os dois lados da superfície.

`Physics.RaycastAll` e as versões com buffer devolvem até um acerto por colisor, mesmo quando o raio cruza várias faces da mesma malha. A Somnium ordena os resultados por distância. Um buffer pequeno conserva os mais próximos. Em caso de empate prevalece a ordem da cena. Os filtros de camadas e gatilhos são os mesmos das outras formas. Um terreno sólido sem componente de corpo usa a máscara de camada 1.

`Collider.Raycast` limita o raio a um único colisor. `Rigidbody.SweepTest` usa a forma do corpo em movimento e respeita os pares ignorados, as máscaras de contato e as juntas. Quando `Physics.autoSyncTransforms` está desligado, chame `Physics.SyncTransforms()` para publicar as mudanças de posição, rotação e escala antes de outra consulta. Consulte [Sincronização física](Sincronizacao-Fisica.md) para detalhes.

## Escolher uma consulta

| Necessidade | Recurso |
| --- | --- |
| Medir a distância até uma superfície | `Physics.Raycast`, `Physics.Linecast` |
| Testar o caminho de um volume | `Physics.SphereCast`, `Physics.BoxCast`, `Physics.CapsuleCast` |
| Verificar o volume já ocupado na origem | `Physics.OverlapSphere`, `Physics.OverlapBox`, `Physics.OverlapCapsule` |
| Obter o ponto mais próximo nos triângulos | `collider.ClosestPoint(posição)` |
| Consultar a caixa envolvente do conjunto | `collider.bounds` |

Quando a caixa ou a cápsula já toca a malha na origem, a varredura simples pode ignorar todo esse colisor. Teste primeiro a sobreposição se precisar detectar essa condição. A caixa envolvente também cobre espaços vazios de uma malha côncava. Para distinguir uma abertura, consulte a superfície exata.

## Limites

As malhas são superfícies estáticas preparadas no projeto e podem ser côncavas. O componente C# `MeshCollider` identifica a forma e informa `convex == false`. Esta versão não cria uma malha convexa em tempo de execução nem permite atribuir `sharedMesh` por script. As consultas de caixa e cápsula mantêm a orientação da sonda durante o percurso. A rotação contínua dos corpos durante um passo é tratada pela simulação física.

Os terrenos usam as alturas, a diagonal de cada célula e os furos da grade. São suportados na raiz da cena, sem rotação e com escalas horizontal e de profundidade diferentes de zero. Em scripts convertidos, os raios contra malhas seguem o intervalo aberto observado na referência de importação. Uma face exatamente na origem ou no limite pode ser descartada. O raio nativo da Somnium aceita o limite.
