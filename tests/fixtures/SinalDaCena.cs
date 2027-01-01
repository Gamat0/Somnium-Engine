// SPDX-License-Identifier: MIT
using UnityEngine;
using UnityEngine.Events;

public class SinalDaCena : MonoBehaviour
{
    public UnityEvent<bool> aoMudar = new UnityEvent<bool>();
    public UnityEvent aoIniciar = new UnityEvent();
    public int contador;
    public float brilho;
    public string texto;
    public GameObject alvo;
    public void Somar(int n) { contador += n; gameObject.name = "Contagem " + contador; }
    public void Iluminar(float x) { brilho = x; }
    public void Legenda(string valor) { texto = valor; }
    public void Trocar(GameObject objeto) { alvo = objeto; if (alvo != null) alvo.name = texto; }
    public void Limpar() { contador = 0; }
    void Start() { aoIniciar.Invoke(); aoMudar.Invoke(false); }
}
