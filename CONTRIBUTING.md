# Como contribuir

Abra a pasta que contém `package.json`. Siga [Compilar e modificar](docs/Compilacao.md) para preparar o ambiente. Faça alterações pequenas e mantenha uma cópia dos projetos usados para experimentar. Os testes de desktop usam diretórios próprios em `build` e `reports`.

## Preparar uma mudança

Use a raiz que contém package.json. O pacote de fontes permite começar com npm.cmd ci. Leia docs/Compilacao.md e docs/Recursos-e-limites-Windows.md. Ao mudar o núcleo compartilhado, gere também o módulo nativo com npm.cmd run core:x64 e compare os dois destinos com npm.cmd run test:x64. Ao mudar o editor, atualize o capítulo correspondente do manual e inclua um teste que possa rodar com uma cópia temporária do projeto. O comando npm.cmd run test:tools arquiva as saídas de cada ferramenta no Windows.

Use C++20 em `native/` para o núcleo e em `native/d3d12/` para o renderizador Windows. A interface nativa usa C# em `managed/windows/`. Escreva os scripts em C# e as operações de autoria em `managed/editor/`. Os shaders da Somnium ficam em `shaders/` e usam HLSL. O adaptador para WebGL 2 fica em `engine/hlsl.ts`. Mantenha a interface e a integração com a plataforma separadas dos cálculos do núcleo e das ferramentas.

Ao alterar o núcleo, rode `npm.cmd run core`. Para a API e as ferramentas C#, rode `npm.cmd run managed`. Para o HLSL do Windows em `shaders/d3d12/`, rode `npm.cmd run native`, `npm.cmd run test:d3d12` e `npm.cmd run test:native`. Para os shaders da Web, rode `npm.cmd run shaders`. Refaça o build após mudar os fontes. O [mapa da arquitetura](docs/Arquitetura.md) identifica as pontes entre essas partes.

- Descreva o objetivo e um caso reproduzível. Para mudanças visuais, compare uma janela de 1440 × 900 com outra de 1100 × 680.
- Escreva um teste de regressão em `tests/unit.ts` para lógica ou um teste de navegador em `tests/*.mjs` para interações. Registre novos cenários em `scripts/verify.mjs`.
- Para alterar o formato, mantenha valores padrão e teste a leitura de documentos anteriores em `engine/model.ts`. Se guardar IDs, confira duplicação, prefabs, exclusão, salvar e reabrir.
- Para uma chamada de script, confira `managed/api/Bridge.md`, `managed/vm/Program.cs`, `engine/world.ts` e os testes da API. Inclua uma pequena demonstração no guia C#.
- Se um objeto usar um novo tipo de recurso, confira quais arquivos vão ao Player em `engine/export.ts`. Importe, reimporte, exporte e teste sem conexão.
- Use os padrões de `.editorconfig`, `.prettierrc.json` e `.clang-format`. Para uma alteração funcional, atualize a documentação em português junto do código.

## Testar o Hub

Depois de compilar com `npm.cmd run native`, execute `npm.cmd run test:hub`. O comando cria um perfil de teste, inicia o Hub, abre editores independentes e cria uma cópia de um estudo. A prova de exclusão usa projetos gerados nesse perfil. Para conferir outro pacote, informe a pasta do programa e uma pasta nova para os resultados depois de `--`.

## Conferir antes de entregar

Rode `npm.cmd run typecheck`, `npm.cmd test` e `npm.cmd run verify`. Para alterações nativas faça também o build correspondente e use `npm.cmd run verify -- --desktop`. As capturas e registros ficam em `reports` ou `build`.

Inclua o resultado da verificação e os limites conhecidos. Preserve o arquivo de licença e os avisos de terceiros. Não inclua projetos pessoais, perfis de teste, caminhos particulares, dependências baixadas em `.deps` ou a arte local opcional do Hub. Ao introduzir uma dependência, atualize o arquivo de versões e os avisos da distribuição.
