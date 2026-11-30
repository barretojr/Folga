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
| 7 | Limpeza: regras, leitor, proteções e textos | `Regra.cs`, `CatalogoDeLimpeza.cs`, `Protecao.cs`, `Limpeza.cs`, `Historico.cs`, `RegrasDoSistema.cs` | MangoDisk (GPL-3.0) | **escrito**, falta testar no Windows |

Na parte 7 saíram os arquivos `.toml`, o `textos.json` e o pacote Tomlyn. O catálogo novo é menor que o antigo:
só entraram pastas de cache, temporários, relatórios e downloads parciais. Os campos de `RegistroHistorico` foram
mantidos, porque são o formato do `historico.jsonl` já gravado nos computadores.

## Pendências antes de falar em licença

A obrigação com as origens **não está encerrada**:

- `RemocaoSegura.cs` não tem cabeçalho nem estava nos créditos antigos, mas nasceu no mesmo commit inicial dos
  arquivos derivados. Não foi comparado com o MangoDisk nem reescrito: a origem não está confirmada.
- `Theme.xaml` (ResetExplode, MIT) não está na tabela. Os créditos antigos diziam que alguns controles partiram do
  tema original, e o aviso da licença MIT saiu junto com o `CREDITOS.md`.
- As versões já publicadas e o histórico do git continuam com o código derivado.

A GPL-3.0 continua valendo até essas pendências serem resolvidas.

Observação: quem reescreveu já tinha visto parte do código original em outras etapas, então isto não é uma
reimplementação "de sala limpa" no sentido jurídico. Para algo além de uso pessoal e entre amigos, vale
consultar alguém de direito autoral.
