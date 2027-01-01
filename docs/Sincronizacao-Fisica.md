# Quando a física enxerga uma mudança de posição

Na Somnium, `Physics.autoSyncTransforms` e `Physics2D.autoSyncTransforms` começam em `true` para preservar os projetos existentes. Cada mundo guarda suas próprias configurações. Reiniciar ou carregar uma cena por substituição restaura o padrão.

Para mover vários objetos e publicar todas as mudanças juntas, desligue a atualização automática antes da primeira escrita. A caixa deste exemplo tem aresta 1 e começa em (0, 0, 5), sozinha na camada de máscara 1.

```csharp
var dir = new Vector3(0, 0, 1);
Physics.autoSyncTransforms = false;
caixa.transform.position = dir * 8;
Physics.Raycast(Vector3.zero, dir, out var antes, 10, 1);  // 4,5
Physics.SyncTransforms();
Physics.Raycast(Vector3.zero, dir, out var depois, 10, 1); // 7,5
```

O `Transform` muda imediatamente. Raios, sobreposições e varreduras usam a posição e a escala publicadas até a chamada explícita, a reativação automática ou o próximo passo físico. O passo publica as poses resolvidas antes dos eventos de contato e de `LateUpdate`. Chamar `SyncTransforms()` sozinho não avança o relógio nem gera contatos.

Em 2D, use `Physics2D.SyncTransforms()`. A profundidade Z usada pelos filtros acompanha a posição XY publicada. A sincronização 3D não publica alterações 2D e vice-versa. Um colisor novo entra com a pose da criação. Ativação, camadas e gatilhos continuam valendo imediatamente.

O alcance desta opção é a consulta de cena pela API C#. A pose inclui posição, orientação e escala. As consultas e os limites de `Collider.bounds` usam a última pose sincronizada. A mira da câmera usa o estado atual.

## Compatibilidade dos raios

O conversor trata `Physics.Raycast`, `RaycastAll` e `RaycastNonAlloc` de scripts Unity em 3D. Se a origem está estritamente dentro de um colisor, o raio segue para o próximo alvo. Scripts nativos da Somnium conservam o acerto interno a distância zero. As duas rotas normalizam a direção e rejeitam o vetor nulo.

[Cenários F01–F03](Contatos-e-Gravidade.md) · [Testes da ponte C# e de mundos independentes](../tests/physics-sync.ts)
