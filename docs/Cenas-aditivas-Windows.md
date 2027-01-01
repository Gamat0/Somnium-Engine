# Compor cenas e usar SceneManager

Use uma cena para o percurso e outras para a vegetação, a luz ou as coleções de objetos que mudam durante a partida. Cada uma conserva seus objetos originais. A composição cria cópias temporárias dos objetos vinculados. Física, eventos e scripts interagem no mesmo mundo.

## Experimente no Bosque das Lanternas

1. Em **Tutoriais**, escolha **Abrir projeto / Bosque das Lanternas**. O comando `Somnium.exe --bosque` abre outra cópia independente.
2. Entre em **Cena > Compor cenas**. A cena Praça recebe o Arvoredo e as Lanternas. Alterne entre a câmera do jogo e a vista do editor. Retire as Lanternas e confira a contagem de luzes na prévia.
3. Selecione o Arvoredo, mova seu ponto de origem e compare. **Cancelar** preserva o projeto. **Aplicar** grava a ordem e o deslocamento. Ctrl + Z desfaz a mudança em uma etapa.
4. Na Hierarquia, clique duas vezes na linha com o ícone de vínculo para editar a cena de origem. Volte a Praça pelo menu Cena. Para excluir uma cena de origem, remova antes os vínculos que apontam para ela.
5. Com as duas cenas vinculadas, pressione F5. Use WASD e Espaço para coletar os quatro cristais. Pressione L para apagar ou acender as lanternas. Veja como a posição do jogador e a pontuação são preservadas.
6. Procure **Lanternas.cs** nos scripts do projeto. Crie uma versão com outra tecla, salve com um novo nome de projeto e faça sua própria exportação.

## Programação

```csharp
using Somnium;

public class Iluminacao : SomniumBehaviour
{
    public string grupo = "Lanternas";
    void Update()
    {
        if (!Input.GetKeyDown(KeyCode.L)) return;
        var luzes = SceneManager.GetSceneByName(grupo);
        if (!luzes.IsValid()) return;
        if (luzes.isLoaded) SceneManager.UnloadScene(luzes);
        else SceneManager.LoadScene(luzes.id, LoadSceneMode.Additive);
    }
}
```

Uma operação que devolve `true` entrou na fila. O resultado estará disponível no passo seguinte da simulação. Nomes repetidos selecionam a primeira ocorrência. Prefira o ID quando houver ambiguidade.

| Método | Uso |
| --- | --- |
| `SceneManager.GetActiveScene()` | Lê a cena principal, que ocupa o índice zero. |
| `SceneManager.sceneCount` e `SceneManager.GetSceneAt(i)` | Percorrem as cenas já ativas. Um índice fora do intervalo resulta em cena inválida. |
| `SceneManager.GetSceneByName(chave)` | Aceita ID ou nome, inclusive de cenas do projeto que estão fora da partida. Leia `id`, `name`, `IsValid()` e `isLoaded`. |
| `SceneManager.IsSceneLoaded(chave)` | Consulta a composição atual. |
| `SceneManager.LoadSceneAdditive(chave, new Vector3(4, 0, 0))` | Instancia uma cena com deslocamento das raízes. |
| `SceneManager.UnloadScene(chave)` | Retira uma cena adicional e os objetos criados por seus componentes. Também aceita uma variável `Scene`. |
| `SceneManager.LoadScene(chave)` | Substitui a cena principal e compõe os vínculos da nova cena. |

## Limites e comportamento

A cena principal define o modo 2D ou 3D, a câmera inicial, a gravidade, o céu e a névoa. Só entram cenas do mesmo modo. Cada origem entra uma vez. A operação não percorre vínculos de segundo nível. O deslocamento afeta as posições das raízes, as chaves de posição e as âncoras fixas no mundo. As relações entre pais, filhos e referências internas são remapeadas a cada instância.

São aceitas até 32 cenas adicionais, com um total de 8.192 objetos e 128 scripts Lua ativos. A operação devolve `false` para um destino ausente, repetido ou incompatível, ou ao tentar remover a cena principal. As cenas residem no projeto em memória. O comando aditivo não lê arquivos em segundo plano. O Windows oferece a janela de composição e o Player Web reproduz os vínculos e as chamadas C#.

## Volumes de pós-processamento

A prévia e a partida combinam os volumes de todas as cenas carregadas. A composição aceita **16 volumes no total**, inclusive os desativados. A janela **Compor cenas** mostra a contagem. Durante a partida, cada solicitação de carga aceita reserva as suas vagas até o próximo passo da simulação. Se faltar espaço, a solicitação retorna `false` e mantém a composição atual.

Os perfis de menor prioridade entram primeiro. Em caso de empate, a cena principal vem primeiro, seguida pelas cenas na ordem de carga. Dentro de cada cena, vale a ordem dos perfis.

O centro de um volume local independente recebe o deslocamento da cena. Um volume ligado a um objeto acompanha a transformação da cópia desse objeto. Se o volume estiver em X = 4 e a cena entrar com deslocamento de 10, seu centro ficará em X = 14 nos dois casos.

Use [`GetComponent<Volume>()`](Volumes-CSharp.md) no objeto carregado para modificar o perfil da instância. Descarregar a cena libera os volumes independentes e os ligados a seus objetos, inclusive clones. Ao recarregar, os perfis partem dos valores salvos na origem.
