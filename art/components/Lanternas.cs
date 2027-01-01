// SPDX-License-Identifier: MIT
using Somnium;

public class Lanternas : SomniumBehaviour
{
    [Tooltip("Cena de iluminação da praça")]
    public string cena = "Lanternas";

    void Update()
    {
        if (!Input.GetKeyDown(KeyCode.L)) return;

        if (SceneManager.IsSceneLoaded(cena))
        {
            if (SceneManager.UnloadScene(cena)) Game.Show("Lanternas apagadas", 1);
        }
        else if (SceneManager.LoadScene(cena, LoadSceneMode.Additive))
        {
            Game.Show("Lanternas acesas", 1);
        }
    }
}
