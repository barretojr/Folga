# Atualização do Folga

## O que o app faz
| Momento | Comportamento |
|---|---|
| Ao abrir | Consulta as releases no GitHub. Havendo versão nova, baixa, confere e instala; reabre como estava. |
| Já aberto | Confere a cada 6 horas. Avisa na bandeja uma vez por versão e mostra a faixa **Atualizar agora** no painel. |
| Ajustes | **Procurar atualização** na hora; dá para desligar o "atualizar ao abrir". |
| Sem internet ou GitHub fora | Segue funcionando e tenta depois. |
| Falhou ao instalar sozinho | Não repete a mesma versão ao abrir: passa a só avisar. |

- **Instalada:** baixa o instalador para `Arquivos de Programas\Folga\atualizacao` (só administrador grava ali) e instala em silêncio.
- **Portátil:** baixa ao lado do `.exe`, renomeia o antigo para `.antigo` e reabre. O nome do arquivo não muda.
- **Portátil como administrador:** só abre a página da release.
- Quem está numa versão `0.x` também recebe pré-releases. Da `1.0.0` em diante, só com **Receber versões de teste** ligado.

## Segurança
- Só aceita arquivos de `github.com/barretojr/Folga/releases/download/`.
- Só executa o que bate com o `SHA256SUMS.txt` da release.
- Isso protege contra download corrompido ou trocado no caminho, **não** contra alguém que tome a conta do GitHub:
  mantenha a verificação em duas etapas. Com o app assinado, o passo seguinte é conferir também a assinatura.

## Como publicar uma versão
1. O que for ficando pronto vai para a branch `pre-release`. Cada envio publica uma **pré-release**.
2. Teste com **Ajustes > Receber versões de teste** ligado. Quem não ligou não recebe.
3. Aprovado, abra um pull request de `pre-release` para a `main` e faça **merge commit**: sai a versão final
   para todos, com tudo o que entrou desde a última final.

A versão é a do `src/Folga/Folga.csproj`; se ela já foi publicada, o último número sobe sozinho, por isso
as finais podem pular números. Mudanças apenas em `.md` ou `docs/` não publicam nada.
O repositório precisa ser **público**.
## Se uma versão sair com problema
Não apague a tag: faça o merge da correção, que sai com um número maior. O app nunca volta para uma versão menor.
