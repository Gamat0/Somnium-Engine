// SPDX-License-Identifier: MIT
using UnityEngine;

// Mude a velocidade ou a amplitude no Inspetor antes de apertar Jogar.
public class Oficina : MonoBehaviour
{
    public float velocidade = 48f;
    public float amplitude = 32f;
    HingeJoint motor, mola;
    Light cobre, gelo;
    UIElement leitura;
    bool direita = true;

    void Start()
    {
        motor = GameObject.Find("Pêndulo a motor").GetComponent<HingeJoint>();
        mola = GameObject.Find("Pêndulo com mola").GetComponent<HingeJoint>();
        cobre = GameObject.Find("Holofote âmbar").GetComponent<Light>();
        gelo = GameObject.Find("Luz azul").GetComponent<Light>();
        leitura = GameObject.Find("Leitura").GetComponent<UIElement>();
        Inverter(true);
        Mostrar();
    }

    void Inverter(bool sentido)
    {
        direita = sentido;
        var comando = motor.motor;
        comando.targetVelocity = (direita ? 1f : -1f) * Mathf.Clamp(velocidade, 5f, 120f);
        motor.motor = comando;
        var retorno = mola.spring;
        retorno.targetPosition = (direita ? -1f : 1f) * Mathf.Clamp(amplitude, 0f, 40f);
        mola.spring = retorno;
    }

    void Mostrar()
    {
        leitura.text = (motor.useMotor ? "Motor ligado" : "Motor livre") +
            (cobre.shadows == LightShadows.Hard ? "    /    Bordas rígidas" : "    /    Bordas suaves") +
            (cobre.shadowStrength < .75f ? "    /    50%" : "    /    100%");
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.Space))
        {
            motor.useMotor = !motor.useMotor;
            if (motor.useMotor) Inverter(!direita);
            else
            {
                var retorno = mola.spring;
                retorno.targetPosition = 0f;
                mola.spring = retorno;
            }
            Mostrar();
        }
        if (Input.GetKeyDown(KeyCode.L))
        {
            cobre.shadows = gelo.shadows = cobre.shadows == LightShadows.Hard ? LightShadows.Soft : LightShadows.Hard;
            Mostrar();
        }
        if (Input.GetKeyDown(KeyCode.S))
        {
            cobre.shadowStrength = gelo.shadowStrength = cobre.shadowStrength < .75f ? 1f : .5f;
            Mostrar();
        }
        if (motor.useMotor && (direita ? motor.angle > 37f : motor.angle < -37f)) Inverter(!direita);
    }
}
