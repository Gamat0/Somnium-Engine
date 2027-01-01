// SPDX-License-Identifier: MIT
using System.Text.Json.Nodes;
using System.Windows.Forms;

namespace Somnium.Windows;

public sealed partial class NativeSession
{
    // Mesmos trajetos de tests/routes.mjs e tests/orbit.mjs. O passo lógico é
    // sempre 1/60 s. O parâmetro stride muda apenas a frequência de captura.
    public async Task RunExampleAsync(string key, Func<Task> draw, int stride = 8)
    {
        var input = new GameInput();
        async Task Advance(int count)
        {
            while (count > 0 && State["status"]!.ToString() == "playing")
            {
                int frames = Math.Min(count, Math.Clamp(stride, 1, 60));
                await TickAsync(frames, input);
                await draw();
                count -= frames;
            }
        }
        async Task Hold(Keys button, int frames)
        {
            input.Press(button);
            await Advance(frames);
            input.Release(button);
        }

        switch (key)
        {
            case "tides":
                await Advance(24);
                // Um salto por ilha. Soltar a direção antes de pousar evita atravessar o limite.
                foreach (int steps in new[] { 48, 47, 48, 47, 47, 48 })
                {
                    input.Press(Keys.Space);
                    await Hold(Keys.D, steps);
                    input.Release(Keys.Space);
                    await Advance(24);
                }
                if (State["score"]!.GetValue<int>() != 5)
                    throw new InvalidDataException("Jardim das Marés · faltaram pérolas. " + State);
                break;
            case "lookout":
                await Hold(Keys.A, 60);
                await Hold(Keys.W, 70);
                await Advance(4);
                for (int turn = 0; turn < 3; turn++)
                {
                    await Hold(Keys.E, 1);
                    await Advance(2);
                }
                await Hold(Keys.D, 120);
                await Hold(Keys.E, 1);
                await Hold(Keys.A, 60);
                await Hold(Keys.W, 189);
                await Hold(Keys.E, 1);
                await Advance(150);
                if (State["score"]!.GetValue<int>() != 3)
                    throw new InvalidDataException("Mirante do Sol · astrolábio inativo. " + State);
                break;
            case "prism":
                await Advance(18);
                foreach (var (direction, steps) in new[] { (Keys.W, 38), (Keys.D, 128), (Keys.W, 85), (Keys.A, 128) })
                {
                    await Hold(direction, steps - 32);
                    input.Press(Keys.Space);
                    await Hold(direction, 32);
                    input.Release(Keys.Space);
                    await Advance(21);
                }
                if (State["score"]!.GetValue<int>() != 4)
                    throw new InvalidDataException("Prisma · faltaram cristais. " + State + " " + Scene["entities"]!.AsArray().OfType<JsonObject>().First(e => e["tag"]!.ToString() == "player")["position"]);
                break;
            case "doors":
                await Hold(Keys.W, 72);
                await Hold(Keys.A, 55);
                await Hold(Keys.W, 40);
                await Hold(Keys.E, 20);
                if (!State["message"]!.ToString().Contains("trancada"))
                    throw new InvalidDataException("A mensagem da porta trancada não apareceu.");
                await Hold(Keys.D, 110);
                input.Press(Keys.E);
                input.Release(Keys.E);
                await Advance(46);
                await Hold(Keys.W, 40);
                break;
            case "stars":
                await Advance(30);
                foreach (int n in new[] { 50, 49, 51 })
                {
                    input.Press(Keys.Space);
                    await Hold(Keys.D, n);
                    input.Release(Keys.Space);
                    await Advance(26);
                }
                break;
            case "archipelago":
                await Advance(25);
                await Hold(Keys.A, 36);
                await Hold(Keys.D, 72);
                await Hold(Keys.W, 34);
                input.Press(Keys.Space);
                await Hold(Keys.W, 38);
                input.Release(Keys.Space);
                await Hold(Keys.A, 36);
                await Hold(Keys.W, 15);
                break;
            case "boreal":
                foreach (var (button, frames) in new[] {
                    (Keys.A, 68), (Keys.W, 70), (Keys.E, 1), (Keys.D, 132), (Keys.E, 1),
                    (Keys.A, 60), (Keys.W, 155), (Keys.A, 70), (Keys.E, 1), (Keys.D, 60), (Keys.E, 1)
                }) await Hold(button, frames);
                await Advance(125);
                break;
            case "orbit":
                var buttonId = Hud.OfType<JsonObject>().First(h => h["type"]!.ToString() == "button")["id"];
                input.Clicks.Add(buttonId!.ToString());
                await Advance(1);
                if (Scene["name"]!.ToString() != "Setor 7")
                    throw new InvalidDataException("O botão de entrada não carregou o Setor 7.");
                input.Press(Keys.Space);
                await Advance(70);
                foreach (int dx in new[] { -3, 6, -3, 4, -8 })
                {
                    int frames = Math.Abs(dx) * 8;
                    await Hold(dx < 0 ? Keys.A : Keys.D, frames);
                    await Advance(75 - frames);
                }
                await Advance(50);
                if (State["score"]!.GetValue<int>() != 6 || State["health"]!.GetValue<int>() != 3)
                    throw new InvalidDataException("O piloto não completou as seis ondas sem dano.");
                break;
            default: throw new ArgumentException("Exemplo desconhecido.", nameof(key));
        }
        if (State["status"]!.ToString() != "won")
            throw new InvalidDataException($"{key} · O percurso terminou sem vitória. {State}");
    }
}
