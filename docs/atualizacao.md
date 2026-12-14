# Atualização do Folga

## O que o app faz
| Momento | Comportamento |
|---|---|
| Ao abrir | Consulta as releases no GitHub. Havendo versão nova, baixa, confere e instala; reabre como estava. |
| Já aberto | Uma conexão aberta com o servidor do projeto traz versão nova, som e aviso na hora. De reserva, confere a cada 5 minutos. Confere também ao abrir a janela, ao voltar da suspensão, ao desbloquear o PC e quando a rede volta, no máximo uma vez a cada 2 minutos. |
| Achou versão nova | Avisa na bandeja (e lembra uma vez por dia), põe **Atualizar para…** no menu do ícone e mostra a faixa **Atualizar agora** no painel. |
| Instalar sem atrapalhar | **Ligado de início**, junto com "consultar a internet", "atualizar ao abrir" e "abrir com o Windows" (esta última na primeira abertura): é o que garante que toda instalação receba correções. Instala sozinho só com a janela e o overlay fechados e sem jogo, gravação, teste de rede ou análise em andamento. |
| Ajustes | **Procurar atualização** na hora; dá para desligar o "atualizar ao abrir". |
| Som de brincadeira | Botão no painel, com o assobio do app ou um WAV cadastrado lá (até 5 s). Vem ligada e a pessoa desliga em Ajustes. Toca na hora, sem balão; um segundo som em menos de 10 s é ignorado e som velho não toca depois. Nunca toca com jogo, tela cheia, apresentação ou tela bloqueada. |
| Sem internet ou GitHub fora | Segue funcionando e tenta depois. |
| Falhou ao instalar sozinho | Só tenta a mesma versão de novo depois de um dia (uma hora, se a versão atual foi desativada). |
| Versão desativada no painel | Abaixo da versão mínima: a rotina de fundo instala sozinho mesmo com "instalar sem atrapalhar" desligado (ela não instala com jogo aberto); com a janela aberta, ela trava até atualizar. Atalhos e o menu do ícone continuam valendo. Só trava se o servidor respondeu e a versão que substitui está publicada. Quem desligou "consultar a internet" não é alcançado. Vale da 3.1.0 em diante. |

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
