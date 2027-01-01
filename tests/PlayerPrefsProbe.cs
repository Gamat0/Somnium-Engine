// SPDX-License-Identifier: MIT
using Somnium;

// Script de teste executado pelo mesmo compilador e VM no Windows e na Web.
public class PlayerPrefsProbe : SomniumBehaviour
{
    public string mode = "read";

    bool Defaults()
    {
        return !PlayerPrefs.HasKey("fase")
            && PlayerPrefs.GetInt("fase", -1) == -1
            && PlayerPrefs.GetFloat("volume", 0.75f) == 0.75f
            && PlayerPrefs.GetString("nome", "anônimo") == "anônimo"
            && PlayerPrefs.GetString("vazio") == "";
    }

    bool Expected()
    {
        return PlayerPrefs.HasKey("fase") && PlayerPrefs.GetInt("fase") == -17
            && PlayerPrefs.GetFloat("fase", -1f) == -1f
            && PlayerPrefs.GetString("fase", "padrão") == "padrão"
            && PlayerPrefs.GetFloat("volume") == 0.42f
            && PlayerPrefs.GetInt("volume", 9) == 9
            && PlayerPrefs.GetString("nome") == "João\n小星 🎮"
            && PlayerPrefs.GetString("vazio", "usaria padrão") == ""
            && PlayerPrefs.GetInt("__proto__") == int.MinValue
            && PlayerPrefs.GetInt("constructor") == int.MaxValue
            && !PlayerPrefs.HasKey("FASE") && !PlayerPrefs.HasKey("temporário")
            && Game.Restore("fase") == 73;
    }

    void Start()
    {
        bool ok;
        if (mode == "write")
        {
            PlayerPrefs.SetString("fase", "1");
            PlayerPrefs.SetInt("fase", -17);
            PlayerPrefs.SetFloat("volume", 0.42f);
            PlayerPrefs.SetString("nome", "João\n小星 🎮");
            PlayerPrefs.SetString("vazio", "");
            PlayerPrefs.SetInt("__proto__", int.MinValue);
            PlayerPrefs.SetInt("constructor", int.MaxValue);
            PlayerPrefs.SetInt("temporário", 123);
            PlayerPrefs.DeleteKey("temporário");
            PlayerPrefs.DeleteKey("inexistente");
            Game.Save("fase", 73);
            PlayerPrefs.Save();
            ok = Expected();
        }
        else if (mode == "clear")
        {
            ok = Expected();
            PlayerPrefs.DeleteAll();
            ok = ok && Defaults() && Game.Restore("fase") == 73;
        }
        else if (mode == "cleared")
            ok = Defaults() && Game.Restore("fase") == 73;
        else if (mode == "empty")
            ok = Defaults() && Game.Restore("fase") == 0;
        else
            ok = Expected();
        Game.Show(ok ? mode : "falhou", 5f);
    }
}
