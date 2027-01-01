# Oficina de luz e movimento

No Hub, escolha **Aprender → Oficina de luz e movimento** e crie uma cópia. Também é possível abrir **Tutoriais → Abrir projeto / Oficina de luz e movimento** no editor Windows ou usar `Somnium.Editor.exe --oficina`. O pacote de exemplos inclui o projeto editável em **Projetos** e uma partida portátil em **Estudos**. Para editar na Web, abra o arquivo `.somnium` no editor Web.

## Compare os dois pêndulos

Clique em **Jogar** e dê foco à vista **Jogo**. O pêndulo a motor alterna o sentido ao passar de 37° para cada lado. No segundo pêndulo, a mola persegue um novo ângulo sempre que o motor inverte. A esfera no centro cai sobre uma malha triangular.

| Tecla | O que observar |
| --- | --- |
| **Espaço** | O motor é desligado e o primeiro pêndulo fica sob a ação da gravidade. O alvo da mola volta a zero. Pressione de novo para retomar a oscilação. |
| **L** | Os contornos das sombras do holofote âmbar e da luz azul alternam entre suaves e rígidos. |
| **S** | A força das duas sombras alterna entre 100% e 50%. A iluminação das áreas já expostas permanece igual. |

Use **Pausar** e avance um passo para comparar as posições. Clique em **Parar** para voltar à cena de edição.

## Mude uma variável

1. Na Hierarquia, selecione **Comandos**. No script **Oficina**, reduza `velocidade` de 48 para 24 e deixe `amplitude` em 32. Jogue novamente. O motor leva mais tempo para inverter e a mola tem mais tempo para se aproximar do alvo.
2. Pare. Selecione **Pêndulo com mola**. Abra **Física e navegação → Juntas** e reduza o amortecimento. Compare quanto a haste ultrapassa o alvo. Mantenha o motor desta junta desligado para a mola atuar.
3. Na vista **Jogo**, abra **Stats** e escolha **Física**. Filtre por **Dobradiça**, **Molas** ou **Malha**. Clique para selecionar o objeto associado. Em **Sombras**, o filtro **No atlas** indica as fontes locais escolhidas para a câmera base. A lista depende das opções de sombra e da vista renderizada.
4. Salve uma cópia do projeto para conservar seus ajustes. Para mudar os comandos, edite `Oficina.cs` no projeto.

O script restringe a velocidade de demonstração a 5–120 °/s e a amplitude a 0–40°. Os batentes das duas dobradiças estão em ±44°. Esses valores pertencem ao exemplo.

[Dobradiças](Dobradicas.md) · [Controle por C#](Dobradicas-CSharp.md) · [Colisores de malha](Editar-Colisores-de-Malha-Windows.md) · [Sombras locais](Sombras-locais-D3D12.md)
