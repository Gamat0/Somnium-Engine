// SPDX-License-Identifier: MIT
using Somnium;

// Os dois relógios usam o mesmo componente. O mecanismo central guarda o estado do enigma.
public sealed class RelogioSolar : SomniumBehaviour
{
    public GameObject astrolabio;
    public bool oeste;

    void OnInteract()
    {
        if (astrolabio.GetComponent<MiranteSolar>().Girar(oeste))
            GetComponent<AudioSource>()?.Play();
    }
}
