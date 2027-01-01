// SPDX-License-Identifier: MIT
using UnityEngine;
using UnityEngine.SceneManagement;

// M altera a instância da esfera URP-Lit sem editar o material da biblioteca.
public class Perfis : MonoBehaviour
{
    Material esfera;
    Renderer superficie;
#if !UNITY_5_3_OR_NEWER
    Somnium.Volume volume;
    float pesoInicial;
    bool reduzirLuz, cinema;
    Camera baseOrbital, aneis;
    Somnium.ScreenPass cinza, negativo;
    bool suave;
    void AtualizarOrbita()
    {
        if (Input.GetKeyDown(KeyCode.X) && aneis) aneis.enabled = !aneis.enabled;
        if (Input.GetKeyDown(KeyCode.Z) && aneis)
        {
            var dados = Somnium.CameraExtensions.GetUniversalAdditionalCameraData(aneis);
            dados.clearDepth = !dados.clearDepth;
        }
        if (cinza != null && Input.GetKeyDown(KeyCode.G)) cinza.enabled = !cinza.enabled;
        if (negativo != null && Input.GetKeyDown(KeyCode.N)) negativo.enabled = !negativo.enabled;
        if (Input.GetKeyDown(KeyCode.I))
        {
            suave = !suave;
            if (cinza != null) cinza.intensity = suave ? .4f : 1f;
            if (negativo != null) negativo.intensity = suave ? .4f : 1f;
            if (cinza != null && !cinza.enabled && (negativo == null || !negativo.enabled)) cinza.enabled = true;
        }
    }
#endif
    Color emissao;
    float metal, brilho;
    int idLuz;
    bool acesa;

    void Start()
    {
        var alvo = GameObject.Find("URP-Lit");
        if (alvo && alvo.GetComponent<Renderer>())
        {
            superficie = alvo.GetComponent<Renderer>();
            esfera = superficie.material;
            idLuz = Shader.PropertyToID("_EmissionColor");
            if (esfera.HasProperty(idLuz))
            {
                emissao = esfera.GetColor(idLuz);
                brilho = esfera.GetFloat("_Smoothness");
                metal = esfera.GetFloat("_Metallic");
            }
        }
        var cena = SceneManager.GetActiveScene();
        Debug.Log("Perfil " + (cena.buildIndex + 1) + " / " + SceneManager.sceneCountInBuildSettings + "    " + cena.name);
#if !UNITY_5_3_OR_NEWER
        var origem = GameObject.Find(cena.name);
        if (origem) volume = origem.GetComponent<Somnium.Volume>();
        if (volume) pesoInicial = volume.weight;
        if (cena.buildIndex == 3 && Camera.main)
        {
            baseOrbital = Camera.main;
            var pilha = Somnium.CameraExtensions.GetUniversalAdditionalCameraData(baseOrbital).cameraStack;
            if (pilha != null && pilha.Count > 0) aneis = pilha[0];
            if (baseOrbital.screenPassCount > 0) cinza = baseOrbital.GetScreenPass(0);
            if (baseOrbital.screenPassCount > 1) negativo = baseOrbital.GetScreenPass(1);
        }
        Somnium.Game.Show(cena.name, 3600);
#endif
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.M) && esfera != null && esfera.HasProperty(idLuz))
        {
            acesa = !acesa;
            esfera.SetFloat("_Smoothness", acesa ? .85f : brilho);
            esfera.SetFloat("_Metallic", acesa ? .1f : metal);
            esfera.SetColor(idLuz, acesa ? new Color(.07f, .6f, 2.8f) : emissao);
        }
        // C muda apenas esta esfera e permite recuperar o material com um segundo toque.
        if (Input.GetKeyDown(KeyCode.C) && superficie)
        {
            if (superficie.HasPropertyBlock()) superficie.SetPropertyBlock(null);
            else
            {
                var cor = new MaterialPropertyBlock();
                cor.SetColor("_BaseColor", new Color(1, .24f, .05f));
                superficie.SetPropertyBlock(cor);
            }
        }
#if !UNITY_5_3_OR_NEWER
        if (baseOrbital) AtualizarOrbita();
        // Nas cenas 2 e 3, V alterna o peso e H testa a exposição em uma cópia do perfil.
        if (volume && Input.GetKeyDown(KeyCode.V))
            volume.weight = volume.weight > 0 ? 0 : pesoInicial;
        // Refaça a cópia a partir do perfil original para comparar H e T em qualquer ordem.
        if (volume && (Input.GetKeyDown(KeyCode.H) || Input.GetKeyDown(KeyCode.T)))
        {
            if (Input.GetKeyDown(KeyCode.H)) reduzirLuz = !reduzirLuz;
            if (Input.GetKeyDown(KeyCode.T)) cinema = !cinema;
            if (volume.HasInstantiatedProfile()) volume.profile = null;
            if (reduzirLuz && volume.profile.TryGet(out Somnium.ColorAdjustments ajuste))
                ajuste.postExposure.Override(ajuste.postExposure.value - 2);
            if (cinema)
            {
                if (!volume.profile.TryGet(out Somnium.LiftGammaGain rodas))
                    rodas = volume.profile.Add<Somnium.LiftGammaGain>();
                rodas.lift.Override(new Vector4(.97f, 1, 1.04f, .01f));
                rodas.gamma.Override(new Vector4(1.05f, 1, .96f, .03f));
                rodas.gain.Override(new Vector4(1.1f, 1.02f, .91f, .04f));
            }
        }
#endif
        if (Input.GetKeyDown(KeyCode.Alpha1)) SceneManager.LoadScene(0);
        else if (Input.GetKeyDown(KeyCode.Alpha2)) SceneManager.LoadScene(1);
        else if (Input.GetKeyDown(KeyCode.Alpha3)) SceneManager.LoadScene(2);
        else if (Input.GetKeyDown(KeyCode.Alpha4)) SceneManager.LoadScene(3);
        else if (Input.GetKeyDown(KeyCode.Space))
        {
            int proxima = (SceneManager.GetActiveScene().buildIndex + 1) % SceneManager.sceneCountInBuildSettings;
            SceneManager.LoadScene(proxima);
        }
    }
}
