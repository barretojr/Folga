# Code signing policy

> **Situação:** pedido ainda não aprovado. As versões publicadas hoje **não são assinadas**.

Free code signing provided by [SignPath.io](https://about.signpath.io), certificate by [SignPath Foundation](https://signpath.org)

## Equipe
| Papel | Quem |
|---|---|
| Autor (committer) | [barretojr](https://github.com/barretojr) |
| Revisor de contribuições de terceiros | [barretojr](https://github.com/barretojr) |
| Aprovador de cada assinatura | [barretojr](https://github.com/barretojr) |

Todos usam verificação em duas etapas no GitHub e na SignPath.

## O que é assinado
Só o que o workflow `Publicar` compila a partir deste repositório: o instalador, o executável portátil e os binários do Folga.
Bibliotecas de terceiros não são assinadas em nome do projeto. O PawnIO não vai dentro do pacote.

## Privacidade
Veja [privacidade.txt](privacidade.txt).

---

## Como pedir (passo a passo do dono do projeto)
1. Ligue a verificação em duas etapas no GitHub.
2. Confirme que o repositório está público, com `LICENSE` e releases publicadas.
3. Preencha o pedido em https://signpath.org/apply. A aprovação não é garantida: eles pedem algum
   reconhecimento verificável do projeto.
4. Ponto a perguntar a eles: o instalador oferece o PawnIO, que é proprietário e instalado pelo `winget`.
   Os termos recusam componentes proprietários **no pacote**; se não aceitarem, a opção sai do instalador.

## Depois de aprovado
1. Guardar o token da SignPath nos *secrets* do repositório.
2. No workflow, assinar os binários antes de montar o instalador e assinar o instalador depois
   (ação `signpath/github-action-submit-signing-request`).
3. Cada release passa a esperar a aprovação manual da assinatura.
4. Tirar o aviso "ainda não aprovado" desta página e acrescentar a linha de crédito nas notas das releases.

Mesmo assinado, o aviso do SmartScreen só some conforme a reputação se acumula.