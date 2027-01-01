# Skybox e luz direcional

Na vista **Cena**, abra **Iluminação → Selecionar luz**. Se a cena ainda não tiver céu, use **Ativar Skybox**. Se faltar uma luz, **Criar sol direcional** cria e conecta a fonte em uma única ação. As cenas 3D vazias já começam com céu e luz.

## Mova o sol

1. Selecione uma luz do tipo **Direcional** na Hierarquia. No Inspetor, clique em **Usar como sol do Skybox**. Se aparecer **Usar sol automático**, essa luz já está vinculada.
2. Com o ponteiro sobre a vista Cena, solte o botão direito e pressione **E**. Arraste um anel de rotação ou edite os números de **Transformação**. Em eixos locais, X muda a altura e Y gira a direção horizontal. Mover a luz deixa a posição do sol no céu intacta.
3. Para uma vista rápida, escolha **Posição solar → Manhã**, **Meio-dia**, **Entardecer** ou **Noite**. A opção grava a rotação local da luz. Um objeto pai inclinado também afeta a direção. No meio do dia, incline a câmera para cima para encontrar o disco.
4. Ative as sombras no projeto, na luz e nas malhas. Verifique a direção da sombra em uma superfície plana. Sua projeção se afasta do sol. As opções **Céu da cena** e **Iluminação da cena** no menu controlam apenas a visualização no editor.

## Ajuste o ambiente

Abra **Iluminação → Ambiente da cena** e expanda **Céu e sol** no Inspetor. A janela **Luzes e efeitos** também oferece esses controles em **Ambiente**.

| Controle | Resultado |
| --- | --- |
| Sol | Em Automático, a direcional ativa de maior intensidade entre as visíveis fornece o sol. Se a fonte vinculada estiver inativa ou fora das camadas da câmera, outra direcional disponível assume o lugar. |
| Diâmetro | De 0 a 20 graus. Zero oculta disco e halo sem apagar a luz que incide nos objetos. |
| Panorama | Use o céu procedural ou escolha uma imagem equirretangular 360° de proporção 2:1. Importe a imagem para o projeto antes de selecioná-la. |
| Giro | Gira o panorama na horizontal, sem deslocar o sol. Para uma foto que já contém o sol, alinhe a luz com a foto e reduza o diâmetro a zero. |
| Nuvens e bruma | Alteram a cobertura do céu procedural e a difusão da luz junto ao horizonte. A bruma também influencia o halo. |
| Exposição e tonalidade | Ajustam o céu de −4 a +4 EV e aplicam uma cor. A exposição dos objetos continua nos volumes. |

O céu procedural passa por crepúsculo e estrelas conforme a luz cruza o horizonte. Uma imagem panorâmica conserva a fotografia. Para escurecer os objetos à noite, ajuste também a intensidade, as cores do ambiente e a névoa. Uma direcional com intensidade zero ainda orienta o céu, mas não desenha disco nem projeta sombras. Sem direcional disponível, há céu sem sol.

## Experimente o Farol da Enseada

No Hub, escolha **Aprender → Farol da Enseada** e crie uma cópia. No editor, o menu **Tutoriais** abre o roteiro. Para abrir o exemplo pelo terminal na pasta da Somnium, execute `Somnium.Editor.exe --farol-solar`.

- **F5** inicia ou encerra o jogo.
- **1**, **2**, **3** e **4** fixam manhã, meio-dia, entardecer e noite.
- **←** e **→** ajustam o horário manualmente. **Espaço** retoma ou pausa o ciclo de 90 segundos.
- **H** mostra os controles. Ao anoitecer, observe as balizas na trilha e a luz do farol.

O script `CicloSolar.cs` assume a rotação ao iniciar a partida. Para testar a orientação escolhida no editor durante o jogo, desative o componente do script. Encerrar a prévia preserva a cena editada.

## Controle por C#

Em outra cena 3D com Skybox, adicione este componente a um objeto. A pequena oscilação de altura mantém o sol perto do horizonte ao olhar na direção do eixo −Z.

```csharp
using UnityEngine;

public class SolDaTarde : MonoBehaviour
{
    float tempo;

    void Update()
    {
        Light sol = RenderSettings.sun;
        if (!sol) return;
        tempo += Time.deltaTime;
        float altura = 10 + 8 * Mathf.Sin(tempo * 0.4f);
        sol.transform.localEulerAngles = new Vector3(-altura, -165, 0);
    }
}
```

Atribua uma `Light` direcional a `RenderSettings.sun` para trocar a referência durante a partida. Atribuir `null` restaura a escolha automática. Na Somnium, os raios seguem o eixo local −Z e o disco aparece na direção oposta. A rotação dos pais participa do cálculo. A escala e a posição ficam de fora.

## Importação e limites

Ao [importar uma cena da Unity](Importar-da-Unity-Windows.md), a Somnium lê a referência `m_Sun`. Se a câmera usa um material de céu, a importação avisa que o aproximou pelo céu procedural. A câmera com fundo sólido mantém a cor. Materiais de Skybox personalizados, cubemaps de seis faces e iluminação global calculada a partir do panorama não são convertidos. A pilha de câmeras desenha o fundo uma vez na câmera Base.

Cenas anteriores com fundo de cor ou Lagoa conservam o comportamento original. Se uma delas usava a posição da direcional para iluminar, ajuste a rotação ao passar para o Skybox.
