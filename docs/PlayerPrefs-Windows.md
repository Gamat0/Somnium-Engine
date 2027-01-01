# PlayerPrefs na Somnium

`Somnium.PlayerPrefs` guarda pequenas preferências locais do jogo. Por exemplo, a última fase escolhida, o nome do jogador ou o volume de um efeito. Os valores ficam associados ao ID do projeto e ao perfil local. A prévia do editor e a versão publicada usam espaços diferentes.

## Primeiro teste

Crie um arquivo `Preferencias.cs` pelo [editor C#](Scripts-Windows.md), anexe o componente a um objeto ativo e inicie a partida duas vezes. A mensagem mostra o número de inícios registrados. Para recomeçar a contagem, remova apenas a chave `inicios`.

```csharp
using Somnium;

public class Preferencias : SomniumBehaviour
{
    void Start()
    {
        int inicios = PlayerPrefs.GetInt("inicios", 0) + 1;
        PlayerPrefs.SetInt("inicios", inicios);

        if (!PlayerPrefs.HasKey("apelido"))
            PlayerPrefs.SetString("apelido", "Viajante");

        float volume = PlayerPrefs.GetFloat("volumeEfeito", 0.75f);
        PlayerPrefs.SetFloat("volumeEfeito", volume);
        PlayerPrefs.Save();

        string nome = PlayerPrefs.GetString("apelido");
        Game.Show(nome + " • Partida " + inicios, 3f);
    }
}
```

Guardar `volumeEfeito` não altera o volume do sistema. Cabe ao jogo usar o valor na sua lógica de áudio.

## API

| Operação | Efeito |
| --- | --- |
| `SetInt(chave, valor)`, `SetFloat(chave, valor)`, `SetString(chave, valor)` | Criam ou substituem o valor e o tipo da chave. |
| `GetInt(chave, padrão)`, `GetFloat(chave, padrão)`, `GetString(chave, padrão)` | Devolvem o valor gravado se o tipo coincidir. Chave ausente ou tipo diferente devolve o padrão informado. Sem o segundo argumento, os padrões são `0`, `0f` e `""`. |
| `HasKey(chave)` | Indica se a chave existe, inclusive quando seu valor é zero ou uma string vazia. |
| `DeleteKey(chave)` | Remove apenas essa preferência. Ignora uma chave ausente. |
| `DeleteAll()` | Limpa apenas PlayerPrefs do projeto, perfil e modo atuais. Preserva `Game.Save`, as configurações do player e os demais projetos. |
| `Save()` | Solicita a gravação das alterações no próximo retorno da simulação ao player. Também permite tentar novamente após uma falha de gravação. |

A leitura de uma alteração é imediata dentro da simulação. A Somnium agrupa as mudanças de cada lote de passos em uma gravação automática. Várias chamadas a `Save()` durante o mesmo lote produzem no máximo um envio. O método retorna `void`. Uma interrupção antes da entrega do quadro pode perder as últimas mudanças. Consulte o Console se o armazenamento estiver indisponível.

## Onde os valores ficam

| Ambiente | Local |
| --- | --- |
| Prévia no Windows | `%LOCALAPPDATA%\Somnium\Previas\<hash>.prefs.json` |
| Jogo publicado no Windows | `%LOCALAPPDATA%\Somnium\Partidas\<hash>.prefs.json` |
| Prévia Web | Chave `somnium.prefs.preview.<id>` do `localStorage` |
| Jogo publicado na Web | Chave `somnium.prefs.release.<id>` do `localStorage` |
| Sessão nativa sem `SaveDirectory`, incluindo testes isolados | Apenas na memória até abrir outra sessão. |

No Windows, `<hash>` identifica o ID do projeto de forma compatível com os nomes de arquivos usados por `Game.Save`. Os arquivos antigos `<hash>.json` continuam disponíveis por `Game.Restore`. Na Web, cada origem e perfil do navegador têm seu próprio armazenamento. O navegador pode bloquear ou limitar gravações locais, inclusive ao abrir arquivos HTML diretamente.

Trocar o nome do projeto mantendo o mesmo ID preserva o perfil. Duas cópias com o mesmo ID no mesmo ambiente e perfil compartilham as preferências. Escolha IDs distintos para jogos diferentes. O formato é JSON local versionado, sem sincronização em nuvem ou sigilo. Evite guardar senhas, credenciais ou informações sensíveis.

## Limites e recuperação

- Há até 256 chaves por conjunto de preferências e 256 KiB no JSON em UTF-8.
- A chave diferencia maiúsculas e minúsculas, ocupa de 1 a 128 unidades UTF-16 e não aceita o caractere NUL. Cada string aceita até 4.096 unidades UTF-16.
- Os números são `int` de 32 bits ou `float` finitos. Chaves ou valores inválidos geram `ArgumentException`. Exceder a capacidade do conjunto gera `InvalidOperationException` e preserva o valor anterior.
- Se os dados tiverem formato inválido ou versão incompatível, a sessão registra um aviso, preserva o conteúdo anterior e permite trabalhar em memória. Se reconhecer alterações feitas por outra janela desde a leitura, o player preserva a cópia externa. Reabra a partida para ler a versão atual.
- Para zerar somente a contagem do exemplo, chame `PlayerPrefs.DeleteKey("inicios")` dentro de um método do script. Reserve `DeleteAll()` para uma ação explícita de restaurar as preferências do jogo.

## Verificação local

Na raiz da Somnium, com as dependências instaladas, `node tests/player-prefs.mjs --unit --windows` exercita as regras de armazenamento e compila a API e o código da sessão nativa em uma pasta isolada, mesmo antes de atualizar a VM.

Com a VM, o compilador e o núcleo Windows atualizados, rode `node tests/player-prefs.mjs --windows`. O teste executa o mesmo script C# no worker Web em Node com armazenamento simulado e em `NativeSession` com o núcleo C++ x64. Verifica leitura e escrita entre sessões, isolamento, limpeza de preferências e preservação de progresso e de dados inválidos. Sem `--windows`, executa a parte Web. Os testes não usam o perfil pessoal do Windows ou do navegador.
