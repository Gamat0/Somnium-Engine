// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    void VerifyBodyInspector(Action<bool, string> check)
    {
        var sections = expanded.ToArray();
        var groups = bodyGroups.ToArray();
        void Paint(string name = "")
        {
            using var bitmap = new Bitmap(details.Width, details.Height);
            details.DrawToBitmap(bitmap, details.ClientRectangle);
            if (name != "") bitmap.Save(Path.Combine(test!, name + ".png"), ImageFormat.Png);
        }
        bool Has(string tip) => details.Targets.Any(t => t.Tip.StartsWith(tip, StringComparison.Ordinal));
        void Press(string tip, int drag = 0)
        {
            Paint();
            var hit = details.Targets.LastOrDefault(t => drag == 0 ? t.Tip == tip && t.Click != null :
                t.Slide != null && t.Tip.StartsWith(tip + "  ·", StringComparison.Ordinal));
            if (hit == null) throw new InvalidDataException("Controle de física ausente no Inspetor · " + tip);
            var point = new Point(hit.Area.Left + hit.Area.Width / 2, hit.Area.Top + hit.Area.Height / 2);
            details.Exercise(point, drag == 0 ? null : point with { X = point.X + drag });
            Paint();
        }
        JsonObject Add(string shape)
        {
            PickEntity("");
            CreateEntity("empty");
            AddComponent("collider", shape);
            MakeDynamic();
            return ActiveEntity!["collider"]!.AsObject();
        }
        try
        {
            bodyGroups.Clear(); bodyGroups.Add("Restrições");
            LoadProject(Read(Library("space.somnium")));
            var first = Add("capsule");
            string id = selected;
            first["gravity"] = -2;
            first["angularVelocity"] = new JsonArray(1, 2, 0);
            first["rotationLocks"] = 3;
            var second = Add("capsule");
            second["gravity"] = .25;
            second["angularVelocity"] = new JsonArray(3, 4, 2);
            second["rotationLocks"] = 4;
            PickManyFromViewport([id, selected], false);
            SetSections(false, "rigidbody");
            Paint("inspetor-corpos-3d");
            check(Has("Mass ·") && Has("Automatic Tensor ·") && Has("Use Gravity ·") &&
                Has("Cinemático") && Has("Travar posição Z") && Has("Travar rotação Y"), "Corpos 3D com seis restrições e controles de massa");
            check(!Has("Simulado") && !Has("Massa automática"), "O corpo 3D omite controles exclusivos de Rigidbody2D");
            int before = undo.Count;
            Press("Restrições");
            check(!Has("Travar posição X") && undo.Count == before, "Recolher restrições preserva o histórico");
            Press("Restrições");
            Press("Travar rotação X");
            check(first.N("rotationLocks") == 3 && second.N("rotationLocks") == 5 && undo.Count == before + 1,
                "Trava mista em X preserva os demais bits de cada corpo");
            Press("Usar gravidade"); check(first.N("gravity") == 0 && second.N("gravity") == 0, "Desativar gravidade em lote");
            Press("Usar gravidade"); check(first.N("gravity") == -2 && second.N("gravity") == .25, "Restaurar o fator de cada corpo");
            Press("Inércia automática");
            check(Has("Inércia X") && Has("Eixos de inércia Z"), "Tensor manual revela os momentos e eixos");
            Press("Inércia automática");
            check(first["inertiaTensor"] == null && second["inertiaTensor"] == null && !Has("Inércia X"), "Cálculo automático do tensor");
            Press("Cinemático");
            check(!Has("Mass ·") && !Has("Travar rotação") && Has("Travar posição Z") && Has("Collision Detection ·"),
                "Cinemático 3D esconde parâmetros exclusivos do dinâmico");
            Press("Cinemático");
            Press("Movimento inicial");
            check(Has("Giro inicial Z  ·  Valores diferentes"), "Giro em graus identifica eixos mistos");
            Press("Giro inicial Z", 24);
            check(first["angularVelocity"]![0]!.ToString() == "1" && second["angularVelocity"]![0]!.ToString() == "3" &&
                PhysicsRotation.ReadAxis(first, "angularVelocity", 2) == PhysicsRotation.ReadAxis(second, "angularVelocity", 2),
                "Editar o giro em Z mantém X e Y de cada corpo");
            History(false);
            check(SelectedObjects.Select(e => PhysicsRotation.ReadAxis(e["collider"]!.AsObject(), "angularVelocity", 2))
                .Order().SequenceEqual([0d, 2d]), "Um desfazer restaura o giro de ambos os corpos");

            SetSections(false, "collider");
            Paint("inspetor-capsula-3d");
            check(Has("Raio") && Has("Altura") && Has("Direction ·") && !Has("Tamanho X"), "Cápsula 3D com raio, altura e direção");
            Press("Material físico");
            check(Has("Friction ·") && Has("Bounce Combine ·"), "Material físico permite ajustar as duas combinações");
            Press("Sensor");
            check(!Has("Material físico") && !Has("Friction ·"), "Sensores não exibem respostas de contato");
            Press("Camadas");
            check(Has("Escolher camadas · Camada física") && Has("Escolher camadas · Máscara"),
                "Camadas e máscara têm seletores de bits independentes");
            Press("Máscara", -12);
            check(SelectedObjects.All(e => e["collider"].N("mask") == 65523 && e["collider"].N("layer") == 1),
                "Máscara numérica em lote preserva os grupos de origem");
            var colliders = SelectedObjects.Select(e => e["collider"]!.AsObject()).ToArray();
            before = undo.Count;
            ToggleBodyLayer(colliders, "layer", 1);
            check(undo.Count == before && colliders.All(c => c.N("layer") == 1),
                "Tentar remover a última camada física não altera a seleção");
            ToggleBodyLayer(colliders, "layer", 8);
            ToggleBodyLayer(colliders, "mask", 4);
            check(colliders.All(c => c.N("layer") == 9 && c.N("mask") == 65527),
                "Alternar bits de grupo e máscara conserva os demais bits");
            var sample = ActiveEntity!["collider"]!.DeepClone().AsObject();
            sample["size"] = new JsonArray(1, 3, 1);
            SetCapsuleDirection(sample, false, "x");
            SetLocalRadius(sample, false, .75);
            check(JsonNode.DeepEquals(sample["size"], new JsonArray(3, 1.5, 1.5)) && LocalRadius(sample, false) == .75,
                "Trocar o eixo 3D preserva a altura ao ajustar o raio");
            sample["type"] = "static"; sample["gravity"] = 0;
            SetInspectorBodyType(sample, "dynamic");
            check(sample.S("type") == "dynamic" && sample.N("gravity") == 1, "Ativar corpo dinâmico aplica a gravidade inicial");
            sample["type"] = "static"; sample["gravity"] = -.5;
            SetInspectorBodyType(sample, "dynamic");
            check(sample.N("gravity") == -.5, "Ativar corpo dinâmico conserva gravidade personalizada");

            LoadProject(Read(Library("flat.somnium")));
            var planar = Add("capsule");
            planar["mass"] = 3.75;
            SetSections(false, "rigidbody");
            Paint("inspetor-corpo-2d");
            check(Has("Body Type ·") && Has("Gravity Scale ·") && Has("Travar posição Y") && Has("Travar rotação Z") &&
                !Has("Travar posição Z") && !Has("Travar rotação X") && !Has("Giro inicial X"), "Corpo 2D expõe apenas movimento XY e giro Z");
            Press("Travar rotação Z");
            check(planar.N("rotationLocks") == 4, "Trava planar usa o bit Z");
            Press("Simulado");
            check(!planar.B("simulated", true), "Simulado começa ativo e pode ser desligado");
            Press("Simulado");
            Press("Massa automática");
            check(planar.B("simulated") && planar.B("useAutoMass") && Has("1.785398 kg · Calculada pela área e densidade") &&
                !Has("Massa (kg)  ·  Clique"), "Massa automática exibe o valor em kg sem editar o campo manual");
            Paint("inspetor-massa-automatica-2d");
            SetSections(false, "collider");
            Paint("inspetor-densidade-2d");
            Press("Densidade (kg/m²)", 25);
            check(planar.N("density") == 1.25 && planar.N("mass") == 3.75, "Editar densidade a partir de 1 preserva a massa manual");
            SetSections(false, "rigidbody");
            Paint();
            check(Has("2.231748 kg · Calculada pela área e densidade"), "A massa acompanha a edição da densidade no colisor");
            SetSections(false, "collider");
            Press("Sensor");
            check(!Has("Density ·") && planar.N("density") == 1.25, "Um sensor preserva a densidade configurada sem exibir um controle inativo");
            SetSections(false, "rigidbody");
            Paint();
            check(Has("1 kg · Sensor ou densidade zero"), "O sensor indica a massa automática de segurança");
            SetSections(false, "collider");
            Press("Sensor");
            Press("Densidade (kg/m²)", -125);
            SetSections(false, "rigidbody");
            Paint();
            check(planar.N("density") == 0 && Has("1 kg · Sensor ou densidade zero"), "Densidade zero indica massa automática de 1 kg");
            Press("Massa automática");
            check(!planar.B("useAutoMass") && Has("Massa (kg)  ·  Clique") && planar.N("mass") == 3.75,
                "Desativar massa automática restaura o campo manual");
            SetSections(false, "collider");
            Paint();
            check(Has("Tamanho X") && Has("Direction ·") && !Has("Altura") && !Has("Density ·"), "Cápsula 2D mantém tamanho e direção separados");
            planar["size"] = new JsonArray(2, 4, 9);
            SetCapsuleDirection(planar, true, "x");
            check(JsonNode.DeepEquals(planar["size"], new JsonArray(2, 4, 9)), "Mudar direção 2D preserva o vetor de tamanho");
            planar["shape"] = "sphere";
            Paint();
            check(Has("Raio") && !Has("Direction ·"), "Círculo 2D expõe raio sem direção");
            Press("Raio", 10);
            check(JsonNode.DeepEquals(planar["size"]![0], planar["size"]![1]) && planar["size"]![2]!.ToString() == "9",
                "Raio do círculo preserva o eixo Z");
            SetInspectorBodyType(planar, "static");
            Paint();
            check(Has("Simulado") && Has("Body Type ·") && Has("Collision Detection ·") && !Has("Massa automática"),
                "Colisor estático 2D mantém simulação e detecção sem massa dinâmica");

            // Casos de engine/body-access.ts também medidos em tests/body-simulation2d.ts.
            SetInspectorBodyType(planar, "dynamic");
            planar["shape"] = "box"; planar["useAutoMass"] = true; planar["density"] = 2;
            planar["size"] = new JsonArray(2, 3, 1);
            var owner = ActiveEntity!;
            owner["scale"] = new JsonArray(-2, 3, 100);
            SetSections(false, "rigidbody");
            Paint();
            check(Has("72 kg · Calculada") && planar.N("mass") == 3.75, "A caixa usa a escala absoluta em XY sem alterar a massa manual");
            planar["shape"] = "sphere";
            check(Math.Abs(InspectorMass2D(planar) - 8 * Math.PI) < 1e-10, "O círculo usa o menor diâmetro com escala");
            planar["shape"] = "capsule";
            owner["scale"] = new JsonArray(1, 1, 1);
            foreach (string axis in new[] { "x", "y" })
            {
                planar["capsuleAxis"] = axis;
                planar["size"] = axis == "x" ? new JsonArray(5, 2, 1) : new JsonArray(2, 5, 1);
                check(Math.Abs(InspectorMass2D(planar) - (12 + 2 * Math.PI)) < 1e-10, "Massa da cápsula no eixo " + axis);
            }
            planar["size"] = new JsonArray(2, 1, 1);
            check(Math.Abs(InspectorMass2D(planar) - 2 * Math.PI) < 1e-10, "Cápsula curta usa a área circular das pontas");
            planar["shape"] = "box"; planar["size"] = new JsonArray(2, 3, 1);
            owner["scale"] = new JsonArray(0, 1, 1);
            check(Math.Abs(InspectorMass2D(planar) - .012) < 1e-10, "A menor dimensão física é 0,002");
            owner["scale"] = new JsonArray(-2, 3, 1);
            planar["density"] = 1e-6;
            check(InspectorMass2D(planar) == .0001, "Limite inferior da massa automática");
            planar["density"] = 1e6;
            check(InspectorMass2D(planar) == 1e6, "Limite superior da massa automática");
            planar["density"] = 2;
            var peer = Add("box");
            peer["useAutoMass"] = true; peer["density"] = 2; peer["size"] = new JsonArray(2, 3, 1);
            PickManyFromViewport([owner.S("id"), selected], false);
            SetSections(false, "rigidbody");
            int history = undo.Count;
            Paint("inspetor-massas-diferentes-2d");
            check(Has("Massas diferentes · 12 a 72 kg") && undo.Count == history, "A multisseleção compara as escalas de cada objeto");
            peer.Parent!["scale"] = new JsonArray(2, -3, 1);
            Paint();
            check(Has("72 kg · Calculada") && !Has("Massas diferentes"), "Escalas distintas com a mesma massa mostram um valor comum");
            peer["useAutoMass"] = false; peer["mass"] = 72;
            Paint();
            check(Has("72 kg · Modos de massa diferentes") && !Has("Massa (kg)  ·  Clique"),
                "Modos diferentes preservam a massa comum sem editar valores manuais");
            peer["mass"] = 4.5;
            Paint();
            check(Has("Massas diferentes · 4.5 a 72 kg · Modos de massa diferentes") && planar.N("mass") == 3.75,
                "A comparação mista usa a massa efetiva de cada corpo");
            peer["mass"] = 72.0000001;
            Paint();
            check(Has("Massas diferentes · 72 a 72.0000001 kg"), "O arredondamento não oculta diferenças menores que seis casas");
        }
        finally
        {
            expanded.Clear(); expanded.UnionWith(sections);
            bodyGroups.Clear(); bodyGroups.UnionWith(groups);
            details.Offset = 0;
        }
    }
}
