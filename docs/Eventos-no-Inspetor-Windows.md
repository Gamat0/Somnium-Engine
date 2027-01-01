# Eventos no Inspetor

Um botão pode enviar o mesmo sinal para uma luz, uma animação e um texto. O script decide quando chamar `Invoke`. A lista do Inspetor guarda os destinos, as funções, a ordem e os argumentos de cada chamada.

## Comece sem escrever código

Selecione um botão e, na seção **Interface**, use **Adicionar evento de clique (C#)**. A Somnium anexa um script editável chamado `EventoDeClique.cs`. Outros botões podem reutilizar o mesmo arquivo e ter listas de chamadas diferentes.

Em **Ao Clicar ()**, use **+**, arraste uma luz para a linha e escolha **Light → enabled (bool)**. Desmarque o argumento para apagar a luz ao clicar. Para usar o mesmo botão como interruptor, siga o exemplo abaixo.

## Ligue um botão a uma luz

1. Crie um script C# chamado `InterruptorVisual.cs` e cole o exemplo abaixo. Adicione o script ao objeto que recebe o clique.
2. Adicione uma luz à cena. No Inspetor do botão, abra **Ao Alternar (bool)** e pressione **+**.
3. Arraste o objeto de luz da Hierarquia para o campo de destino. O botão circular abre a busca de objetos. Escolha **Light** e a propriedade **enabled** no grupo **Dinâmico**.
4. Pressione **Ctrl + S**. Reabra o projeto, inicie o jogo e clique no botão. O sinal alterna a luz entre acesa e apagada.

```csharp
using Somnium;
using Somnium.Events;

public class InterruptorVisual : SomniumBehaviour
{
    public bool ligado = true;
    public UnityEvent<bool> aoAlternar = new();

    void Start() => aoAlternar.Invoke(ligado);

    void OnClick()
    {
        ligado = !ligado;
        aoAlternar.Invoke(ligado);
    }
}
```

Para acionar também uma legenda, crie outra linha, selecione um objeto com interface e escolha **UIElement** e **text (string)**. Digite a mensagem na própria linha. Esse texto fixo é enviado a cada chamada, inclusive a de `Start`.

## Escolha a função

- **Dinâmico** encaminha os argumentos de `Invoke`, na mesma ordem e com os mesmos tipos. Um evento pode fornecer até quatro valores.
- **Parâmetros estáticos** executa uma função sem argumentos ou envia um valor fixo de tipo `int`, `float`, `bool`, `string` ou `GameObject`. O termo estático se refere aqui ao valor salvo. O método pertence à instância selecionada.
- **Sem função** limpa a função e mantém a linha disponível. Um alvo ou método ausente fica identificado no Inspetor. Se você o restaurar, confira o vínculo antes de jogar.

O menu inclui métodos públicos de instância com retorno `void` e propriedades com escrita pública. Os parâmetros devem coincidir exatamente. Métodos genéricos, obsoletos, assíncronos, com parâmetros por referência ou com retorno de valor ficam fora da lista. O editor oferece ações compatíveis de GameObject, Transform, Renderer, Light, AudioSource, Animator, Camera, UIElement e Volume conforme os componentes presentes.

## Organize a lista

Arraste pela alça da linha ou use as setas. O botão **−** remove a linha selecionada. Duplique um vínculo pelo menu de contexto no Windows ou pelo botão da linha na Web. **Ctrl + Z** desfaz uma edição ou uma reordenação e **Ctrl + Y** refaz. Cada campo aceita até 256 vínculos.

No menu do campo, escolha **Copiar chamadas**. Abra outro evento compatível na mesma cena e use **Colar no fim**. Os vínculos atuais ficam no início da lista. No Windows, o menu da linha também oferece **Copiar vínculo** e **Localizar destino**. Se o receptor, o argumento ou a assinatura não combinar com o novo evento, a opção de colar fica indisponível.

Para comparar o jogo com e sem um grupo de respostas, use **Desligar todas**. **Ativar desligadas na partida** volta a executar essas chamadas durante o jogo. Para recuperar exatamente os estados anteriores, use **Ctrl + Z**.

No Windows, o filtro do Inspetor também procura o evento, a função e o destino. Ao selecionar vários objetos, um traço indica valores diferentes. Editar um argumento comum preserva os demais vínculos de cada objeto. Se os tamanhos das listas forem diferentes, selecione os objetos separadamente para adicionar chamadas.

- **Desligado** guarda a configuração e pula essa chamada.
- **Em execução** é o estado inicial. A função responde durante a partida no editor e no jogo exportado.
- **Editor e execução** também permite responder a invocações em contexto de edição. A Somnium executa os scripts de jogo durante a partida. Abrir, selecionar ou salvar uma cena nunca dispara um evento.

## Eventos vindos da Unity

Abra o [importador](Importar-da-Unity-Windows.md) com o pacote ou com a cena, os prefabs e os scripts em texto junto dos arquivos `.meta`. Selecione cada cena ou prefab e use **Ver vínculos** para conferir as chamadas antes de importar. As alterações de uma instância ficam nessa cópia. Um `Button.onClick` da UGUI aparece em **Ao Clicar**. Confira os avisos de destinos ausentes, salve o projeto e teste as chamadas no jogo. A prévia não executa as funções.

## Campos e persistência

O Inspetor reconhece campos públicos e campos privados com `[SerializeField]`, inclusive classes derivadas de `UnityEvent`. Inicialize campos `readonly` na declaração. Use `[Header]` e `[Tooltip]` para orientar quem monta a cena. Ao renomear um campo, `[FormerlySerializedAs("nomeAnterior")]` permite recuperar os vínculos anteriores.

`[HideInInspector]` oculta a lista e preserva as chamadas já gravadas. Um campo com `[NonSerialized]` não recebe vínculos do projeto.

Os vínculos pertencem à instância do componente. São gravados na cena ou no prefab do projeto e usam os identificadores dos objetos e dos componentes. Renomear um objeto preserva o destino. Ao duplicar uma hierarquia, as referências internas passam para a cópia. Prefabs devem usar alvos internos. Uma referência de argumento `GameObject` que perdeu o objeto fornece `null`. Uma chamada cujo receptor desapareceu é ignorada.

As chamadas persistentes vêm antes das inscrições feitas com `AddListener`. `RemoveListener` e `RemoveAllListeners` afetam as inscrições feitas pelo código. Para examinar as chamadas salvas, use `GetPersistentEventCount`, `GetPersistentTarget`, `GetPersistentMethodName` e `GetPersistentListenerState`. Alterar o estado pelo código com `SetPersistentListenerState` vale para a partida atual.

Consulte também [Eventos e reuso](Eventos-e-reuso-Windows.md) e a referência de comportamento da Unity para [eventos personalizados no Inspetor](https://docs.unity3d.com/6000.0/Documentation/Manual/unity-events.html) e [estados de chamada](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/Events.UnityEventCallState.html).
