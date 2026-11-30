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
| 7 | Limpeza: regras, leitor, proteções e textos | `Regras/`, `Regra.cs`, `Protecao.cs`, `Limpeza.cs`, `RegrasDoSistema.cs` | MangoDisk (GPL-3.0) | a fazer |

Enquanto houver parte "a fazer", a obrigação com aquela origem continua. A GPL-3.0 do Folga vem do item 7:
só depois dele dá para escolher outra licença.

Observação: quem reescreveu já tinha visto parte do código original em outras etapas, então isto não é uma
reimplementação "de sala limpa" no sentido jurídico. Para algo além de uso pessoal e entre amigos, vale
consultar alguém de direito autoral.
