# Atualização do Folga

## O que o app faz
| Momento | Comportamento |
|---|---|
| Ao abrir | Consulta as releases no GitHub. Havendo versão nova, baixa, confere e instala; reabre como estava. |
| Já aberto | Confere de hora em hora (em Ajustes: 15 minutos, 1 hora ou 6 horas). Confere também ao abrir a janela, ao voltar da suspensão, ao desbloquear o PC e quando a rede volta, no máximo uma vez a cada 2 minutos. |
| Achou versão nova | Avisa na bandeja (e lembra uma vez por dia), põe **Atualizar para…** no menu do ícone e mostra a faixa **Atualizar agora** no painel. |
| Instalar sem atrapalhar | **Ligado de início**, junto com "consultar a internet", "atualizar ao abrir" e "abrir com o Windows" (esta última na primeira abertura): é o que garante que toda instalação receba correções. Instala sozinho só com a janela e o overlay fechados e sem jogo, gravação, teste de rede ou análise em andamento. |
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
Os três números da versão:

| Número | Quando sobe | Exemplo |
|---|---|---|
| Primeiro | grande atualização: funções novas de peso, integração com IA | 1.4.2 → 2.0.0 |
| Segundo | atualização pequena | 1.1.0 → 1.2.0 |
| Terceiro | correção | 1.1.0 → 1.1.1 |

1. O que for ficando pronto vai para a branch `pre-release`, de preferência por pull request: ele roda os testes
   e guarda o instalador para baixar, sem publicar nada. Para publicar uma **versão de teste** (soma 1 no terceiro
   número), use **Actions > Publicar > Run workflow** na `pre-release`, com o campo vazio. Ela só chega a quem
   ligou **Ajustes > Receber versões de teste**.
2. Aprovado, abra um pull request de `pre-release` para a `main` e faça **merge commit**. O merge não publica nada.
3. **Actions > Publicar > Run workflow**, branch `main`, e digite a versão (ex.: `1.1.0`). Sai a versão final
   para todos, com tudo o que entrou desde a última final.

A versão digitada precisa ser maior que todas as já publicadas, inclusive as de teste.
Nenhum envio ou merge publica sozinho. O repositório precisa ser **público**.

## Se uma versão sair com problema
Não apague a tag: publique a correção, que sai com um número maior. O app nunca volta para uma versão menor.
