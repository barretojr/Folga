# Reescrita do que veio de outros projetos

Objetivo: o Folga ficar só com código próprio. Cada parte é escrita a partir do que precisa fazer e da documentação
do Windows, sem abrir o original, e o cabeçalho de crédito só sai do arquivo que foi escrito de novo.

| # | Parte | Arquivos | Origem | Situação |
|---|---|---|---|---|
| 1 | Programas que abrem com o Windows | `Inicializacao.cs` | ResetExplode (MIT) | **feito** |
| 2 | Processos que nunca são fechados | `Apps.cs` | ResetExplode (MIT) | **feito** |
| 3 | Achar os jogos instalados | `Jogos.cs` | ResetExplode (MIT) | **feito** |
| 4 | FPS e janela por cima do jogo | `Quadros.cs`, `Sobreposicao.cs` | ResetExplode (MIT) | **feito** |
| 5 | Driver de vídeo | `Driver.cs` | ResetExplode (MIT) | **feito** |
| 6 | Ajustes do Windows, winget, velocidade e mapa de unidades | `Otimizacoes.cs`, `Ferramentas.cs`, `MainWindow.Espaco.cs` | ResetExplode (MIT) | **feito** |
| 7 | Limpeza: regras, leitor, proteções e textos | `Regra.cs`, `CatalogoDeLimpeza.cs`, `Protecao.cs`, `Limpeza.cs`, `Historico.cs`, `RegrasDoSistema.cs` | MangoDisk (GPL-3.0) | **feito** |
| 8 | Tema | `Theme.xaml` (cores, fontes e marca são a identidade do Folga e foram mantidas) | ResetExplode (MIT) | **feito** |
| 9 | Exclusão pelo identificador aberto | `RemocaoSegura.cs` | não confirmada | **feito** |

Na parte 7 saíram os arquivos `.toml`, o `textos.json` e o pacote Tomlyn. O catálogo novo é menor que o antigo:
só entraram pastas de cache, temporários, relatórios e downloads parciais. Os campos de `RegistroHistorico` foram
mantidos, porque são o formato do `historico.jsonl` já gravado nos computadores.

## Conferência

No Windows do GitHub Actions (`.github/workflows/testar.yml`) a solução compila, os testes passam, o modo de captura
desenha as telas sem erro e o instalador é gerado.

### Num PC de verdade (30/11/2026, Windows 11, versão 1.0.12)

Conferido:

- 124 testes passando em Release, inclusive os da categoria Janela. `publicar.ps1` gerou o instalador e o portátil.
- Instalar, instalar por cima, abrir, desinstalar e reinstalar. As preferências ficaram iguais e não houve relatório
  de falha. O driver PawnIO já existia e não foi reinstalado.
- Telas pelo modo de captura, no tamanho padrão, no mínimo e como administrador.
- Limpeza: só a análise, a lista, o item de administrador e o histórico antigo.
- Jogos da Steam e da Riot encontrados. A Epic está instalada sem nenhum jogo.
- Opções gráficas do League of Legends aplicadas e desfeitas, com o arquivo voltando idêntico.
- Memória: Steam, Riot Client, Blitz e NVIDIA Overlay agrupados, sem jogo junto do launcher.
- O Blitz fecha pelo modo do grupo. O NVIDIA Overlay é encerrado, mas o `nvcontainer` o abre de novo na hora.

Corrigido nesta conferência (os dois primeiros já existiam na `pre-release`):

- Ajustes aparecia desenhado por cima da aba anterior.
- Na janela mínima, os totais de memória eram cortados e "Temperatura" quebrava no meio.
- O aviso do grupo dizia "não quis fechar" para app encerrado que voltou sozinho.

Falta conferir à mão antes de levar a branch para a `pre-release`:

- Executar uma limpeza de verdade.
- Com um jogo aberto, "Fechar o grupo" não fechar o launcher dele (há teste automático, mas não foi feito com jogo).
- Marcar o grupo de novo: as chaves antigas `riot` e `nvidia-overlay` não casam mais.
- Rolagem, slider e clique nos controles com o mouse.
- Agrupamento do launcher da Epic aberto.

## Situação das licenças

Todos os arquivos que os créditos antigos apontavam como derivados foram escritos de novo, e o `RemocaoSegura.cs`,
de origem não confirmada, também. Ainda valem:

- As versões já publicadas e o histórico do git continuam com o código antigo, nas licenças de origem.
- A licença do Folga segue a GPL-3.0 até o autor escolher outra (`LICENSE`, `README.md`, `LEIA-ME.txt`, a tela de
  Ajustes e o instalador citam a atual).
- As bibliotecas usadas têm licenças próprias, que continuam valendo com qualquer licença do Folga.

Observação: quem reescreveu já tinha visto parte do código original em outras etapas, então isto não é uma
reimplementação "de sala limpa" no sentido jurídico. Para algo além de uso pessoal e entre amigos, vale
consultar alguém de direito autoral.
