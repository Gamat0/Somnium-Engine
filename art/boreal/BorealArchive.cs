// SPDX-License-Identifier: MIT
using Somnium;

// Registro opcional. Ler a mesma estação duas vezes não duplica a recuperação.
public sealed class BorealArchive : SomniumBehaviour
{
    [Tooltip("Chave de tradução ou texto do registro")]
    public string entry = "@log1";
    [Range(2, 8)] public float duration = 5f;
    public GameObject reader;

    private bool recovered;

    void OnInteract()
    {
        if (!recovered)
        {
            recovered = true;
            Game.SetVariable("records", Game.GetVariable("records") + 1);
            reader.GetComponent<Renderer>().color = new Color(0.25f, 1f, 0.88f);
        }
        GetComponent<AudioSource>()?.Play();
        Game.Show(entry, duration);
    }
}
