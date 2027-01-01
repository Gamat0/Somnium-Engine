// SPDX-License-Identifier: MIT
using Somnium;

public class SomDoSalto : SomniumBehaviour
{
    Rigidbody corpo;
    AudioSource som;

    void Awake()
    {
        corpo = GetComponent<Rigidbody>();
        som = GetComponent<AudioSource>();
    }

    void Update()
    {
        if (Input.GetButtonDown("Jump") && corpo != null && corpo.isGrounded)
            som?.Play();
    }
}
