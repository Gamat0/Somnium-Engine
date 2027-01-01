// SPDX-License-Identifier: MIT
using Somnium;

public class Sonda : SomniumBehaviour
{
    void OnTriggerEnter(Collider outro)
    {
        // Um mesmo disparo pode encostar em duas sondas no mesmo passo.
        if (!outro.gameObject.exists)
            return;

        if (outro.CompareTag("disparo"))
        {
            Destroy(outro.gameObject);
            GetComponent<AudioSource>()?.Play();
            float pontos = Game.AddScore();
            if (pontos > Game.Restore("best"))
                Game.Save("best", pontos);
        }
        else if (outro.CompareTag("player"))
        {
            Game.Damage();
        }
        else
        {
            return;
        }

        Destroy(gameObject);
    }

    void Update()
    {
        if (transform.position.y < -5f)
        {
            Game.Damage();
            Destroy(gameObject);
        }
    }
}
