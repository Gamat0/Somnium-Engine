# Comandos do editor em C#

Um comando pode criar estruturas, organizar a Hierarquia ou configurar os componentes dos objetos selecionados. Ele fica no próprio .somnium e tem uma prévia antes de modificar a cena. Abra Extensões > Gerenciar extensões C#.

## Primeiro comando

1. Crie um arquivo de ferramenta e substitua o texto pelo exemplo abaixo. Ele cria caixas alinhadas com espaço de dois metros entre os centros.
2. Compile e escolha Construção/Fileira. Informe a quantidade, execute a prévia com F5 e gire a vista de cena depois de aplicar.
3. Pressione Ctrl + Z no editor para desfazer o conjunto inteiro. Salve o projeto para guardar a ferramenta.

```cs
using System;
using System.Numerics;
using Somnium.Editor;

public static class Construcao
{
    [MenuItem("Construção/Fileira")]
    public static void Fileira(EditorContext cena, int quantidade = 5)
    {
        if (quantidade < 1 || quantidade > 100)
            throw new ArgumentException("Escolha de 1 a 100 caixas.");
        for (int i = 0; i < quantidade; i++)
        {
            var caixa = cena.Create("box", $"Caixa {i + 1}");
            caixa.Position = new Vector3(i * 2, .5f, 0);
            cena.AddComponent(caixa, "collider");
        }
        cena.Log("Fileira pronta.");
    }
}
```

## Descoberta e parâmetros

Use um método público, estático e síncrono que retorne void. O primeiro parâmetro é EditorContext. A seguir, você pode declarar até 12 parâmetros opcionais com valores iniciais int, float, double, string ou bool. As opções aparecem na janela de prévia. Cada caminho MenuItem é único, admite até 96 caracteres e usa / para separar os níveis.

O Roslyn examina os atributos e valida as assinaturas sem executar os métodos. Para listar comandos depois de abrir o projeto, use Extensões > Carregar comandos do projeto. Os diagnósticos indicam arquivo, linha e coluna.

## Trabalhar com objetos

- cena.Selection contém os objetos selecionados. cena.Objects lista a cena. cena.Find procura pelo nome.
- cena.Create cria um objeto. cena.AddComponent acrescenta um componente. cena.Remove remove um objeto.
- objeto.Name, Tag, Position, Rotation, Scale e Active permitem ler e escrever valores. As transformações usam coordenadas locais. Verifique Locked e Has antes de editar.
- objeto.SetParent altera o parentesco. objeto.Set("mesh", "color", "#46a9ff") ajusta uma propriedade da malha.
- cena.Select define a seleção resultante. cena.Log registra mensagens para o Console.

No arquivo Atelie.cs de Prisma, o comando de escada cria uma série de blocos e os seleciona em conjunto. O comando de numeração percorre a seleção e atualiza os nomes em sequência.

## Onde o código roda

A execução usa a máquina virtual de scripts em um processo separado. A cena de entrada é uma cópia. Corrija erros apontados pela validação e gere outra prévia depois de alterar o código ou os parâmetros. A cena é substituída quando você aplica o resultado. Execute apenas extensões de fontes confiáveis.

O formato de projeto guarda os fontes em editorTools. A exportação de um jogo remove essas ferramentas. Para distribuir o código junto com o projeto, escolha Projeto editável.
