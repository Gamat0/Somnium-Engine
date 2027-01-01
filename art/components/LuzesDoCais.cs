// SPDX-License-Identifier: MIT
using Somnium;

public class LuzesDoCais : SomniumBehaviour
{
    [Range(1, 3)] public int tecla = 1;
    [Range(0f, 1f)] public float repouso = 0.08f;
    Light luz;
    float inicial;
    bool acesa = true;

    void Start()
    {
        luz = GetComponent<Light2D>();
        inicial = luz.intensity;
    }

    void Update()
    {
        var atalho = tecla == 1 ? KeyCode.Alpha1 : tecla == 2 ? KeyCode.Alpha2 : KeyCode.Alpha3;
        if (!Input.GetKeyDown(atalho)) return;
        acesa = !acesa;
        luz.intensity = acesa ? inicial : inicial * repouso;
    }
}
