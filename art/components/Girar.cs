using Somnium;

public class Girar : SomniumBehaviour
{
    [Tooltip("Graus por segundo")]
    public float velocidade = 60f;

    void Start()
    {
        Debug.Log(name + " começou a girar.");
    }

    void Update()
    {
        transform.Rotate(0, 0, velocidade * Time.deltaTime);
    }
}
