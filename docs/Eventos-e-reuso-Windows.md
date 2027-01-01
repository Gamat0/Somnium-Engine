# Eventos, mensagens e reutilização em C#

Para experimentar sem digitar código, abra **Ferramentas → Scripts C# → Modelos de componente → Eventos**. Siga o [exemplo do interruptor](Modelos-CSharp-Windows.md) e use **F5**. No editor C#, pressione **Ctrl + Espaço** para ver as sugestões. Use **Tab** para inserir uma delas.

## Escolher quem recebe o sinal

| Situação | Chamada | Destinatários |
| --- | --- | --- |
| Um grupo conhecido se inscreve para receber uma mudança | `aoAlternar.Invoke(true)` | Funções registradas por `AddListener` |
| Um objeto precisa avisar seus próprios scripts | `SendMessage("DefinirLuz", true)` | O próprio objeto |
| Um botão filho precisa avisar um controlador | `SendMessageUpwards("Confirmar")` | O objeto e seus ancestrais |
| Uma sala deve acender todas as luzes | `sala.BroadcastMessage("DefinirLuz", true)` | A sala e seus descendentes |

Use os três métodos de mensagem em um `GameObject` ou `Component`. Eles chamam métodos de instância dos scripts C# de objetos ativos. Um script com `enabled = false` ainda pode receber mensagens explícitas. Ao desativar o objeto, ele sai da entrega. Os outros objetos ativos continuam elegíveis.

O nome diferencia maiúsculas e minúsculas. Use um único método por nome em cada script, sem parâmetros ou com um argumento compatível. O receptor sem parâmetros ignora o valor. Um retorno comum é descartado. Evite métodos genéricos, assíncronos e parâmetros por referência. A Somnium limita o encadeamento a 32 chamadas aninhadas.

Por padrão, a ausência de receptor gera um erro no Console. Para um efeito opcional, use `SendMessage("Piscar", SendMessageOptions.DontRequireReceiver)`. Erros dentro de um receptor continuam visíveis.

## Inscrever e remover funções

Anexe `Contador.cs` a um objeto ativo. Pressione **Espaço** durante a partida e observe o Console. Ao desligar e religar o componente, o número continua de onde parou e cada toque gera uma única linha.

```csharp
using UnityEngine;
using UnityEngine.Events;

public class Contador : MonoBehaviour
{
    readonly UnityEvent<int> mudou = new UnityEvent<int>();
    int total;

    void OnEnable() => mudou.AddListener(Exibir);
    void OnDisable() => mudou.RemoveListener(Exibir);
    void Exibir(int valor) => Debug.Log("Toques " + valor);

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.Space))
            mudou.Invoke(++total);
    }
}
```

A importação converte `UnityEngine.Events` e `UnityEngine.Pool` para `Somnium.Events` e `Somnium.Pool`. Quem escreve diretamente na Somnium pode usar esses namespaces e herdar de `SomniumBehaviour`.

- `UnityEvent` e `UnityAction` aceitam de zero a quatro argumentos. Cada inscrição conta. Registrar duas vezes o mesmo método no mesmo alvo produz duas chamadas. `RemoveListener` remove ambas. Guarde a referência se usar uma expressão lambda que pretende remover.
- `RemoveAllListeners` limpa as inscrições de execução. Os [vínculos configurados no Inspetor](Eventos-no-Inspetor-Windows.md) continuam salvos e são chamados primeiro, na ordem da lista. A Somnium ignora alvos destruídos e rejeita uma função nula já no registro ou na remoção. A espera com `await` em eventos não está disponível.

## Reutilizar objetos e coleções

Crie `Marcador.cs` em outro objeto ativo. Escolha uma malha **inativa** da cena em `modelo`. O exemplo mostra a cópia enquanto **Espaço** estiver pressionado. Ao soltar, ela volta ao pool e pode ser usada novamente. Não coloque o próprio script na malha que será clonada.

```csharp
using UnityEngine;
using UnityEngine.Pool;

public class Marcador : MonoBehaviour
{
    public GameObject modelo;
    ObjectPool<GameObject> reserva;
    GameObject atual;

    void Awake()
    {
        reserva = new ObjectPool<GameObject>(
            () => Instantiate(modelo),
            item => item.SetActive(true),
            item => item.SetActive(false),
            item => Destroy(item), maxSize: 4);
    }

    void Update()
    {
        if (modelo && !atual && Input.GetKey(KeyCode.Space))
        {
            atual = reserva.Get();
            atual.transform.position = transform.position;
        }
        if (!Input.GetKey(KeyCode.Space)) Devolver();
    }

    void Devolver()
    {
        if (atual) reserva.Release(atual);
        atual = null;
    }

    void OnDisable() => Devolver();
    void OnDestroy() => reserva?.Dispose();
}
```

`maxSize` limita quantos objetos devolvidos ficam guardados. A criação ocorre quando `Get` não encontra um item disponível. `Release` chama a função de devolução e descarta o excedente pela função de destruição. Devolva os itens em uso antes de `Clear` ou `Dispose`, que limpam os inativos e zeram os contadores. Trabalhe em uma única thread.

`ObjectPool<T>` e `LinkedPool<T>` implementam `IObjectPool<T>`. Use `GenericPool<T>` para classes com construtor público vazio. `UnsafeGenericPool<T>` dispensa a verificação de devoluções repetidas. Para coleções, prefira `ListPool<T>`, `HashSetPool<T>` ou `DictionaryPool<TKey, TValue>`. Um bloco como `using (ListPool<int>.Get(out var ids)) { ids.Add(7); }` limpa e devolve a lista ao sair do escopo. Evite guardar referências depois da devolução.

## Converter coordenadas em lote

`Pose` reúne posição e rotação. Use `pose.GetTransformedBy(transform)` para aplicar a hierarquia, ou `pose.GetTransformedBy(outraPose)` para compor duas poses. A frente da Somnium segue o eixo local −Z.

| Métodos de Transform | O que aplicam |
| --- | --- |
| `TransformPoints` e `InverseTransformPoints` | Posição, rotação e escala |
| `TransformVectors` e `InverseTransformVectors` | Rotação e escala |
| `TransformDirections` e `InverseTransformDirections` | Apenas rotação |

Passe um vetor de elementos `Vector3[]` para alterar o próprio conteúdo, ou dois intervalos de mesmo comprimento para manter a origem intacta. Por exemplo, `transform.TransformPoints(locais, mundo)` escreve em `mundo`. Depois, `transform.InverseTransformPoints(mundo)` recupera as coordenadas locais. A operação lê a hierarquia uma vez por lote. Escala nula impede a inversão de pontos e vetores.

## Conferência

Com a API e o núcleo compilados, execute `npm.cmd test` para conferir os exemplos `Contador` e `Marcador` deste guia. Para repetir a verificação no Windows com o núcleo x64, use `npm.cmd run test:x64`.

Consulte também a documentação pública de [SendMessage](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/GameObject.SendMessage.html), [UnityEvent](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/Events.UnityEvent.html), [ObjectPool](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/Pool.ObjectPool_1.html) e [TransformPoints](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/Transform.TransformPoints.html).
