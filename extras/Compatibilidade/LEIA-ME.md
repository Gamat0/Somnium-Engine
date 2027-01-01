# Conversor de scripts C# da Somnium 0.8.0

Abra **Somnium-0.8.0-Conversor.html** ou extraia o ZIP do conversor e abra **Conversor.html** em um navegador atual com WebAssembly. A ferramenta funciona localmente. O pacote inclui o compilador Roslyn em .NET, a API C# da Somnium e os avisos de licença.

## Testar uma migração

1. Clique em **Exemplos**. Confira os scripts de física e de materiais junto com uma sonda de contato em 2D. Compare as duas versões de cada arquivo.
2. Para avaliar seus próprios scripts, reabra a página e clique em **Abrir arquivos .cs** ou arraste o conjunto para a janela. O primeiro lote substitui o exemplo inicial se ele estiver intacto.
3. Pressione **Ctrl + Enter**. O compilador aplica as mesmas regras de adaptação de código da Somnium e verifica as dependências do conjunto. Os componentes e diagnósticos aparecem no Console. Clique em uma mensagem para localizar o trecho na versão convertida.
4. Se faltar um tipo seu, inclua também o arquivo que o declara. Se faltar um tipo da Unity, consulte os guias de compatibilidade. Como exercício, tente chamar `GetComponent<WheelCollider>()` no exemplo e observe a indicação da API ausente. As bibliotecas externas e os pacotes originais não são carregados.
5. Use **Salvar diagnóstico** para guardar a lista em JSON. Quando o lote compilar, clique em **Salvar ZIP**. Extraia os arquivos e importe a pasta Scripts na Somnium pelo menu **Ferramentas → Scripts C# → Importar da IDE**. Confira as mudanças, teste com F5 e salve o projeto. Para importar cenas com seus vínculos, utilize a função Importar da Unity com as fontes e os arquivos .meta originais.
6. Para editar os originais em uma IDE, escolha **Projeto .NET**. Extraia o ZIP, abra `Projeto.csproj` e edite os arquivos em `Scripts`. Rode `dotnet build` com o SDK .NET 10. O projeto usa a mesma biblioteca C# da Somnium e, para fontes da Unity, inclui o gerador Roslyn que atualiza as cópias em `Gerados` a cada compilação. Importe a pasta `Scripts` pelo editor Windows ou o ZIP do projeto pelo editor Web. Cada projeto do conversor é independente de qualquer cena. Confira os nomes antes de substituir componentes.

A página não inicia o jogo. Compilar não comprova a compatibilidade de comportamento nem o resultado da renderização. A análise abrange scripts de jogo, sem UnityEditor e sem referências a DLLs de terceiros. Todos os nomes devem ser distintos, inclusive entre pastas. Os diagnósticos são do Roslyn e podem estar em inglês. Um lote contém até 512 scripts e 4 milhões de caracteres, com até 250 mil por script.

## Compilar a ferramenta a partir do código aberto

Extraia o ZIP de fontes da Somnium 0.8.0, que já contém a pasta `extras/Compatibilidade`. Em PowerShell, na pasta da engine, use os comandos abaixo. O build principal precisa gerar dist/Licencas.txt.

```powershell
npm.cmd ci
npm.cmd run build
npm.cmd run converter
npm.cmd run test:converter
```

Com o SDK .NET 10 instalado ou preparado pela Somnium em `.deps/dotnet`, use `npm.cmd run test:converter -- --sdk` no último passo para compilar os projetos baixados pelo navegador e conferir a reimportação das fontes editadas.

O último comando usa o Edge instalado para conferir a interface e a conversão offline. O conversor usa os mesmos arquivos da compilação do editor em engine/runtime.bin, engine/compiler.bin e engine/dotnet.bin. Para recompilar a VM e o compilador C#, use `npm.cmd run managed` antes do build.

O código do conversor é MIT. O HTML contém os avisos das dependências no botão de licenças. Os pacotes são gerados em release com resumos SHA-256.
