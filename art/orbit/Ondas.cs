// SPDX-License-Identifier: MIT
using Somnium;

public class Ondas : SomniumBehaviour
{
    public const int Meta = 6;

    [Range(0.5f, 3f), Tooltip("Intervalo em segundos entre duas sondas.")]
    public float intervalo = 1.25f;

    private readonly float[] faixas = { 0, -3, 3, 0, 4, -4, 0, 3, 0 };
    private int faixa;
    private float proximaSonda;

    void Awake()
    {
        // Permite testar a fase diretamente no editor, sem passar pelo menu.
        Game.SetVariable("meta", Meta);
    }

    void Update()
    {
        if (Time.time < proximaSonda)
            return;

        Instantiate("Sonda", new Vector3(faixas[faixa], 5.4f, 0));
        faixa = (faixa + 1) % faixas.Length;
        proximaSonda = Time.time + intervalo;
    }

    void LateUpdate()
    {
        // O sexto acerto já foi contabilizado pelos gatilhos deste passo.
        if (Game.score >= Meta)
            Game.Win("Setor protegido!");
    }
}
