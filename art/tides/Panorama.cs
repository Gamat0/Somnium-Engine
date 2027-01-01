// SPDX-License-Identifier: MIT
using Somnium;

// A câmera mantém o horizonte estável durante os saltos. As ilhas distantes
// percorrem só uma fração do caminho aparente das rochas da frente.
public sealed class Panorama : SomniumBehaviour
{
    public GameObject viajante;
    public GameObject ceu;
    public GameObject enseada;
    public float limiteOeste = 0;
    public float limiteLeste = 11.8f;
    [Range(0, 1)] public float paralaxe = 0.38f;
    [Range(1, 20)] public float suavidade = 8;

    private Vector3 origemCeu, origemEnseada;
    private float origemCamera;

    void Awake()
    {
        origemCeu = ceu.transform.position;
        origemEnseada = enseada.transform.position;
        origemCamera = transform.position.x;
    }

    void LateUpdate()
    {
        var pos = transform.position;
        float alvo = Mathf.Clamp(viajante.transform.position.x, limiteOeste, limiteLeste);
        pos.x = Mathf.Lerp(pos.x, alvo, suavidade * Time.deltaTime);
        transform.position = pos;
        Vector3 percurso = Vector3.right * (pos.x - origemCamera);
        ceu.transform.position = origemCeu + percurso;
        enseada.transform.position = origemEnseada + percurso * (1 - paralaxe);
    }
}
