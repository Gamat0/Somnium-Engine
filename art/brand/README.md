# Arte local opcional

O Hub usa a paisagem vetorial de `art/horizon.mjs` por padrão. Para usar uma prévia particular, coloque `SOMNIUM.png` nesta pasta e defina `SOMNIUM_BRAND=1` no ambiente da compilação. Sem a variável ou sem o PNG, a paisagem original permanece. `SOMNIUM_PUBLIC=1` sempre força a arte livre.

O PNG particular pertence ao respectivo titular e fica fora da licença MIT, do Git e do pacote de fontes. Uma compilação que o inclui incorpora a imagem ao HTML do Hub e registra o uso em `dist/Licencas.txt`. O Player e os jogos exportados ficam independentes dessa imagem.

Consulte `docs/Identidade.md` para testar a prévia, restaurar a arte original e conferir a distribuição.
