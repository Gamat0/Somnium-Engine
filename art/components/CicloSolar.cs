// SPDX-License-Identifier: MIT
using UnityEngine;

// Na cena, experimente girar o objeto Sol. Em Play, este componente assume
// a rotação da direcional escolhida em Ambiente > Sol.
public class CicloSolar : MonoBehaviour
{
    [Range(15, 600)] public float duracao = 90;
    [Range(0, 360)] public float inicio = 36;
    public bool automatico = true;
    float fase;
    Light sol;
    public GameObject balizas;
    int faixa = -1;

    void Start()
    {
        sol = RenderSettings.sun;
        fase = inicio;
        Iluminar();
        Ajuda();
    }

    void Ajuda()
    {
#if !UNITY_5_3_OR_NEWER
        Somnium.Game.Show("Espaço   pausar    •    ← →   ajustar    •    1 a 4   horários    •    H   ajuda", 6);
#endif
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.H)) Ajuda();
        if (Input.GetKeyDown(KeyCode.Space)) automatico = !automatico;
        int passo = (Input.GetKey(KeyCode.RightArrow) ? 1 : 0) - (Input.GetKey(KeyCode.LeftArrow) ? 1 : 0);
        if (Input.GetKeyDown(KeyCode.Alpha1)) Fixar(36);
        else if (Input.GetKeyDown(KeyCode.Alpha2)) Fixar(90);
        else if (Input.GetKeyDown(KeyCode.Alpha3)) Fixar(171);
        else if (Input.GetKeyDown(KeyCode.Alpha4)) Fixar(270);
        else if (passo != 0) Fixar(fase + passo * 35 * Time.deltaTime);
        else if (automatico) fase += 360 * Time.deltaTime / Mathf.Max(15, duracao);
        else return;
        fase = Mathf.Repeat(fase, 360);
        Iluminar();
    }

    void Fixar(float angulo)
    {
        fase = angulo;
        automatico = false;
    }

    void Iluminar()
    {
        if (!sol) return;
        // A câmera fica imóvel. O arco baixo mantém o sol no quadro e
        // deixa visível a passagem da sombra do farol sobre a trilha.
        float t = fase * Mathf.Deg2Rad;
        float altura = Mathf.Sin(t);
        sol.transform.localEulerAngles = new Vector3(-17 * altura, -180 + 31 * Mathf.Cos(t), 0);

        // Atualize as cores por pequenas faixas de altura. Mantenha a fonte
        // ativa mesmo de noite, pois sua orientação também controla as estrelas.
        int atual = Mathf.RoundToInt(Mathf.Clamp01((altura + .55f) / 1.55f) * 90);
        if (atual == faixa) return;
        faixa = atual;
        float dia = Mathf.SmoothStep(0, 1, (altura + .53f) / 1.03f);
        float solAlto = Mathf.SmoothStep(0, 1, (altura + .04f) / .94f);
        float crepusculo = 1 - Mathf.SmoothStep(0, 1, Mathf.Abs(altura) / .58f);
        if (balizas && balizas.activeSelf != (altura < .20f)) balizas.SetActive(altura < .20f);
        sol.color = Color.Lerp(new Color(1,.49f,.22f), new Color(1,.97f,.87f), solAlto);
        sol.intensity = .03f + 3.5f * dia + 1.2f * solAlto;
        RenderSettings.ambientIntensity = Mathf.Lerp(.78f, 2.35f, dia);
        RenderSettings.ambientSkyColor = Color.Lerp(new Color(.38f,.55f,.92f), new Color(.89f,.96f,1), dia);
        RenderSettings.ambientGroundColor = Color.Lerp(new Color(.39f,.46f,.78f), new Color(.90f,.83f,.89f), dia);
        var bruma = Color.Lerp(new Color(.09f,.14f,.24f), new Color(.73f,.87f,.95f), dia);
        RenderSettings.fogColor = Color.Lerp(bruma, new Color(.99f,.68f,.53f), crepusculo * .76f);
    }
}
