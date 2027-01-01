# Controlar volumes pelo C#

Um volume reúne ajustes de iluminação e de cor. Durante a partida, o script pode mudar o peso do volume, ligar efeitos e combinar parâmetros de vários perfis. Essas mudanças duram até a cena ser recarregada.

## Experimento de brilho e vinheta

1. Abra uma cena 3D com uma câmera e um objeto iluminado. Uma superfície com emissão forte ajuda a observar o brilho.
2. Crie um objeto vazio ativo. Crie o script `Clima.cs` com o código abaixo e anexe-o ao objeto.
3. Pressione **F5**. A borda escurece e os pontos mais claros recebem brilho. Pressione **H** para alternar o peso entre zero e um. Compare a imagem com os demais ajustes da cena.

```csharp
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public class Clima : MonoBehaviour
{
    private Volume volume;

    void Start()
    {
        volume = GetComponent<Volume>();
        if (!volume) volume = gameObject.AddComponent<Volume>();
        volume.enabled = true;
        volume.isGlobal = true;
        volume.weight = 1;

        var perfil = volume.profile;
        if (!perfil.TryGet(out Bloom brilho))
            brilho = perfil.Add<Bloom>();
        brilho.intensity.Override(1.2f);
        brilho.threshold.Override(.8f);

        if (!perfil.TryGet(out Vignette borda))
            borda = perfil.Add<Vignette>();
        borda.intensity.Override(.65f);
        borda.smoothness.Override(.55f);
        borda.center.Override(new Vector2(.5f, .5f));
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.H))
            volume.weight = volume.weight > 0 ? 0 : 1;
    }
}
```

Se a imagem permanecer igual, verifique se o pós-processamento da câmera está ativo e se a máscara de volumes inclui a camada do objeto. Também é possível anexar o script ao dono de um volume já importado. Em cenas antigas, confira o vínculo do objeto no painel de volumes antes de usar `GetComponent<Volume>()`.

## Ajustar a lente e o grão

Para comparar os controles, consulte as páginas da Unity sobre [distorção de lente](https://docs.unity.com/en-us/engine/6000.0/manual/post-processing-and-full-screen-effects/urp/effect-list/lens-distortion), [grão](https://docs.unity.com/en-us/engine/6000.0/manual/post-processing-and-full-screen-effects/urp/effect-list/film-grain) e [brilho](https://docs.unity.com/en-us/engine/6000.0/manual/post-processing-and-full-screen-effects/urp/effect-list/bloom). A Somnium usa seus próprios shaders. Testar os valores da API não garante imagens idênticas às da Unity.

Para testar a distorção, enquadre uma grade ou uma fileira de janelas. Acrescente este trecho ao fim de `Start()`, depois de configurar a vinheta. O brilho ganha um tom quente e as linhas se curvam mais na horizontal. Use **H** para comparar.

```csharp
brilho.tint.Override(new Color(1f, .75f, .5f));

if (!perfil.TryGet(out LensDistortion lente))
    lente = perfil.Add<LensDistortion>();
lente.intensity.Override(-.4f);
lente.center.Override(new Vector2(.65f, .75f));
lente.xMultiplier.Override(1f);
lente.yMultiplier.Override(.25f);
lente.scale.Override(1.05f);

if (!perfil.TryGet(out FilmGrain grao))
    grao = perfil.Add<FilmGrain>();
grao.intensity.Override(.3f);
grao.response.Override(.8f);
```

O centro da lente fica acima e à direita do centro da imagem. A origem de `center` no script é o canto inferior esquerdo. A Somnium converte a coordenada vertical ao importar e gravar o perfil. O centro da vinheta é independente. Com os dois multiplicadores zerados, a distorção e o zoom ficam inativos.

Quanto maior o valor de `response`, menos grão aparece nas áreas claras. O parâmetro começa em 0,8 na API C#. Perfis antigos sem esse ajuste preservam o grão uniforme. Use `grao.response.overrideState = false` para voltar a herdar a resposta dos volumes anteriores. Para remover todas as alterações locais desse exemplo, use `volume.profile = null`.

## Comparar sombras, meios-tons e realces

Abra **Laboratório de luz**, pressione **F5** e escolha **2** ou **3**. Com **T**, compare o perfil original com **Cinema âmbar**. As sombras ficam um pouco mais frias e os realces ganham calor. Alterne **H** para ver o efeito com menos exposição. Para usar o perfil em outra cena, abra **Volumes e pós-processamento** e escolha **Cinema âmbar** nas predefinições.

Para reproduzir o ajuste por script, acrescente estas linhas ao final de `Start()` do exemplo inicial.

```csharp
if (!perfil.TryGet(out LiftGammaGain rodas))
    rodas = perfil.Add<LiftGammaGain>();
rodas.lift.Override(new Vector4(.97f, 1, 1.04f, .01f));
rodas.gamma.Override(new Vector4(1.05f, 1, .96f, .03f));
rodas.gain.Override(new Vector4(1.1f, 1.02f, .91f, .04f));
```

Cada roda é um `Vector4Parameter`. Os três primeiros valores controlam a cor e W altera a luminosidade. O vetor neutro é `(1, 1, 1, 0)`. A Somnium limita os valores publicados no perfil a 0–2 para RGB e −1–1 para W. O script conserva os valores originais. Para herdar só os meios-tons do volume anterior, use `rodas.gamma.overrideState = false`. O peso do volume afeta os três vetores ativos.

A correção usa deslocamento, potência e multiplicação em luz linear, depois do misturador de canais. A curva é própria da Somnium. Use o [guia de Lift, Gamma e Gain da Unity](https://docs.unity.com/en-us/engine/6000.0/manual/post-processing-and-full-screen-effects/urp/effect-list/lift-gamma-gain) como referência visual e compare a cena após a conversão.

## Duplicar objetos com volumes

No editor, selecione um objeto com volume ou um dos pais dele. Use **Ctrl + D** para duplicar o ramo ou **Ctrl + C** e **Ctrl + V** para conservar os parâmetros do momento da cópia. O novo volume acompanha o novo objeto. Excluir o ramo exclui os volumes vinculados, e **Ctrl + Z** restaura o conjunto. Os volumes independentes permanecem na cena.

Em C#, `Instantiate` replica os parâmetros ativos do volume do objeto de origem. A instância pode receber ajustes próprios. `Destroy` remove o vínculo no fim do ciclo de simulação. O limite de 16 inclui os volumes das cenas aditivas carregadas.

## Editar e restaurar o perfil

A primeira leitura de `volume.profile` cria uma cópia local de `volume.sharedProfile`. Editar a cópia preserva a origem. Atribuir `null` a `volume.profile` volta ao perfil compartilhado. Consulte `HasInstantiatedProfile()` para saber se existe uma cópia. Para aplicar o mesmo perfil a vários volumes por código, crie-o com `ScriptableObject.CreateInstance<VolumeProfile>()` e atribua-o a `sharedProfile` em cada volume. Uma cópia local já existente continua sendo usada até ser removida. Esse é o comportamento adaptado do [Volume da Unity](https://docs.unity3d.com/Packages/com.unity.render-pipelines.core@17.0/api/UnityEngine.Rendering.Volume.html).

Use `perfil.Has<Bloom>()`, `TryGet`, `Add` e `Remove` para consultar e editar os componentes. A coleção `components` permite leitura. Um perfil aceita uma instância de cada efeito. `perfil.Add<Bloom>(true)` marca todos os parâmetros do efeito. A forma sem argumento começa com as substituições desmarcadas. Consulte a referência de [VolumeProfile](https://docs.unity3d.com/Packages/com.unity.render-pipelines.core@17.0/api/UnityEngine.Rendering.VolumeProfile.html).

- `brilho.intensity.value = 1` altera o valor armazenado. Para aplicá-lo à imagem, marque `brilho.intensity.overrideState = true` ou use `brilho.intensity.Override(1)`.
- Em parâmetros com limites, atribuir a `value` aplica a faixa imediatamente. Com `lente.scale.Override(6)`, o script lê 6 e a imagem usa o máximo de 5. Com `lente.scale.value = 6`, o script já lê 5.
- `brilho.active = false` suspende o efeito preservando os parâmetros. `brilho.SetAllOverridesTo(false)` desmarca todos os canais dele.
- `volume.enabled` controla a participação do volume. `weight` vai de 0 a 1. Os volumes de maior `priority` são aplicados por último.
- `isGlobal = false` restringe o efeito à região local. `blendDistance` controla a transição fora da região. Um volume criado por script começa global e usa uma esfera de raio 5 se passar a local.

## Efeitos disponíveis

O compilador reconhece os namespaces `UnityEngine.Rendering`, `UnityEngine.Rendering.Universal` e `UnityEngine.Rendering.HighDefinition`. Os dois últimos usam os mesmos tipos adaptados na Somnium. O [importador de perfis](Pipelines-Unity-Windows.md) e os scripts alimentam os mesmos canais gráficos.

| Efeito | Parâmetros e conversão |
| --- | --- |
| Bloom | `intensity` até 4 na imagem, `threshold` em gama convertido para luz linear até 8, `scatter` de 0 a 1 e `tint` inicialmente branco |
| Vignette | `intensity`, `smoothness`, `color` e `center` com origem inferior esquerda |
| ColorAdjustments | `postExposure` entre −6 e 6 na imagem, `contrast` e `saturation` de −100 a 100, `hueShift` em graus e `colorFilter` |
| WhiteBalance | `temperature` e `tint` de −100 a 100 |
| ChannelMixer | Os nove coeficientes de −200 a 200. Por exemplo, `redOutGreenIn` controla o verde recebido pela saída vermelha |
| LiftGammaGain | `lift`, `gamma` e `gain` em vetores RGBW, com um estado de substituição por vetor |
| SplitToning | `shadows`, `highlights` e `balance` de −100 a 100 |
| LensDistortion | `intensity` de −1 a 1, `center` em coordenadas de 0 a 1, `xMultiplier` e `yMultiplier` de 0 a 1, `scale` de 0,01 a 5 |
| ChromaticAberration | `intensity` de 0 a 1 |
| FilmGrain | `intensity` e `response` de 0 a 1 |
| Tonemapping | `mode` aceita `None`, `Neutral` e `ACES`. As duas curvas são aproximadas pela curva fílmica da Somnium |

O limite é de 16 volumes por cena. Cada objeto admite um volume associado. Perfis importados são convertidos em dados da cena. O compartilhamento de um mesmo arquivo de perfil entre vários objetos na origem não é reconstruído automaticamente. As cores comuns são armazenadas em RGB de 8 bits. As rodas de cor preservam valores de ponto flutuante. Efeitos personalizados, referências externas de textura e passes de renderização específicos de pacotes precisam de adaptação.
