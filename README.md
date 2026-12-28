<div align="center">

<img src="docs/marca.png" width="96" alt="Marca do Folga">

# Folga

### Mais folga para o seu PC.

Veja o que está pesando, libere espaço com segurança e descubra o que segura os seus jogos.<br>
Um app só, em português, para Windows 10 e 11.

Criado por [barretojr](https://github.com/barretojr)

[![Versão](https://img.shields.io/github/v/release/barretojr/Folga?label=vers%C3%A3o&color=74D99F)](https://github.com/barretojr/Folga/releases/latest)
![Windows 10 e 11](https://img.shields.io/badge/Windows-10%20%7C%2011-141716)
![Licença GPL-3.0](https://img.shields.io/badge/licen%C3%A7a-GPL--3.0-141716)

**[⬇ Baixar a versão mais recente](https://github.com/barretojr/Folga/releases/latest)**

<br>

<img src="docs/telas/sensores.png" width="820" alt="Tela de sensores do Folga: temperatura, uso, consumo e clock do processador e da placa de vídeo">

</div>

## O que o Folga resolve

| Você pergunta | O Folga responde |
|---|---|
| **"O que está comendo a minha RAM?"** | Mostra os programas agrupados, quanto cada um usa, e fecha um grupo inteiro por um atalho. |
| **"Cadê o meu espaço em disco?"** | Mostra o que ocupa cada pasta, os 100 maiores arquivos, e limpa caches e temporários depois de você conferir a lista. |
| **"Por que o jogo não roda melhor?"** | Mede uma partida e aponta o limite: placa de vídeo, processador, memória, calor ou FPS travado. |
| **"Se eu trocar uma peça, resolve?"** | Compara processador, placa e RAM em 1080p, 1440p e 4K. |
| **"Meu PC está esquentando?"** | Temperaturas, consumo, clock e ventoinhas em tempo real. |

## Recursos

### 📊 Painel
- **Sua tela inicial:** anéis, gráficos e números em tempo real. Escolha as medidas, a cor e o tamanho, e arraste para organizar.
- **Atalhos:** todos num lugar só, em Ajustes, para trocar ou desligar.

### 🩺 Diagnóstico
- **O que olhar neste PC:** pouco espaço, memória, monitor, temperatura, driver, inicialização e mais, cada item com o que fazer e um botão para a aba certa. Também mostra o que já está certo e o que o Folga mudou e dá para desfazer. Só lê.
- **Peças mal ligadas:** memória abaixo da velocidade do pente, monitor na saída da placa-mãe, placa NVIDIA com menos linhas PCIe ou sem Resizable BAR, e BIOS antiga (inclusive a anterior à correção da Intel de 13ª e 14ª geração).

### 🎮 Para jogar
- **O que limita o jogo:** joga 3 minutos e o Folga diz quem está segurando o desempenho.
- **Overlay** (`Ctrl+Alt+F11`): 21 medidas por cima do jogo (FPS agora, médio, mínimo, máximo, 1% low, CPU, GPU, VRAM, RAM e mais), sem injetar nada nele. Você escolhe cada uma, o canto, o tamanho e o fundo.
- **Gravar partida** (`Ctrl+Alt+F8`): guarda o desempenho segundo a segundo, conta os engasgos, compara com a gravação anterior do mesmo jogo e sugere o que mudar.
- **Histórico de FPS:** a média de cada jogo, guardada só no seu PC, se você marcar.
- **Opções gráficas:** ajusta os jogos compatíveis ao seu hardware e desfaz quando você quiser.
- **Processador e placa por jogo:** núcleos usados, prioridade e placa de vídeo dedicada, sem mexer nos arquivos do jogo.
- **Modo jogo:** fecha o que você escolheu antes de abrir o jogo.
- **Biblioteca** da Steam, Epic e Riot, com teste de ping.

<div align="center">
<img src="docs/telas/gargalo.png" width="720" alt="Calculadora de gargalo: processador, placa de vídeo e RAM comparados em três resoluções">
</div>

### 🤖 Com a sua IA
- **Assistente dentro do app:** um clique e o seu Claude analisa o PC e responde no Folga, sem terminal. Mostra quanto gastou e só repete sozinho se você deixar.
- **Analise meu PC:** ligue o Folga ao Claude, Codex, Antigravity ou opencode e peça o diagnóstico. A IA que você já usa lê os dados por um servidor MCP, só de leitura.
- **Gasta pouco:** o Folga já entrega os problemas encontrados e o caminho para resolver; a IA explica e prioriza. Há pedidos prontos para jogos, espaço e internet.
- **Sem instalar nada na IA:** exporte o diagnóstico em um arquivo e anexe na conversa.

### 🌐 Rede e Ulanzi Deck
- **Velocidade da internet:** na hora ou de tempos em tempos, com o último resultado guardado.
- **DNS:** troca entre servidores conhecidos e volta como era.
- **Placa de rede (cabo):** desliga economias de energia que atrasam pacotes (LSO v2, Ethernet com eficiência de energia, Ethernet Verde, Gigabit Lite, modo de economia) e trava a velocidade em 1 Gbps Full Duplex. Mostra só o que o driver da sua placa oferece e guarda o valor de antes para voltar.
- **Ulanzi Deck:** sensores, rede e ações em teclas, com o [plugin do Folga](https://github.com/barretojr/com.ulanzi.folga.ulanziPlugin).

### 🧹 Para liberar
- **Memória:** o que ocupa a RAM, app por app, com um grupo para fechar de uma vez (`Ctrl+Alt+F10`).
- **Limpeza:** caches de navegadores, programas e ferramentas de desenvolvimento, temporários e downloads pela metade.
- **Espaço:** o que pesa em cada unidade.
- **Otimizar:** ajustes do Windows (privacidade e segundo plano) que voltam como eram e remoção de apps de fábrica.
- **Inicialização:** o que abre junto com o Windows.

### 🛠 Para cuidar
- **Rede:** escolha o DNS (Google, Cloudflare, Quad9, AdGuard ou Control D), veja qual responde mais rápido e volte atrás com um clique.
- **Sensores** e **Meu PC:** tudo o que o computador tem, pronto para copiar e mandar a quem vai ajudar.
- **Driver de vídeo:** avisa quando há versão nova da NVIDIA ou da AMD e abre a página oficial.
- **Apps e ferramentas:** instalar e atualizar pelo winget, reparar o Windows (DISM, SFC, CHKDSK) e testar internet, mouse e monitor.
- **Ulanzi Deck:** os botões do deck controlam o Folga, por um plugin em repositório próprio.

## Feito para não estragar nada

- **Nada é apagado sem confirmação.** Analisar só lê.
- **Sem botão mágico de "limpar RAM":** esvaziar o cache do Windows baixa o número por um tempo, mas não resolve falta de memória.
- **Sistema, Defender, drivers e o Vanguard** não aparecem na lista de fechar.
- **Com um jogo aberto,** o launcher da loja dele não é fechado.
- **Sem anúncios e sem cadastro obrigatório. Dados de uso só saem se você ligar.** Veja o que sai do computador em [Privacidade](docs/privacidade.txt).
- **Código aberto:** qualquer pessoa pode ler o que o app faz.

## Baixar

| | Instalada (recomendada) | Portátil |
|---|---|---|
| Arquivo | `Folga-x.y.z-instalador.exe` | `Folga-x.y.z-portatil.exe` |
| Permissão | administrador | usuário comum |
| Onde fica | Arquivos de Programas | onde você quiser |
| Abrir com o Windows | tarefa agendada elevada (sem pedido do UAC) | chave Run |

A versão instalada tem tudo: FPS, temperatura da CPU, troca de DNS, limpeza das pastas do Windows (`Windows\Temp` e `Windows\SystemTemp` parados há 7 dias, despejos de travamento há 14 dias, relatórios de erro de todos os usuários, downloads do Windows Update, Otimização de Entrega e sobras de instalação de driver) e controle de programas abertos como administrador. Para o Windows antigo há o botão da Limpeza de Disco da Microsoft.

> **Na primeira vez o Windows mostra um aviso**, porque o app ainda não tem assinatura digital. Baixe só pela [página de releases](https://github.com/barretojr/Folga/releases) e, se quiser, confira o arquivo pelo `SHA256SUMS.txt`.

O app se atualiza sozinho pelas releases. Detalhes em [docs/atualizacao.md](docs/atualizacao.md).

Na primeira abertura de uma instalação nova, um assistente curto pergunta sobre internet e atualização, sensores, IA, jogos e abrir com o Windows (que já vem ligado). Dá para pular, e refazer em Ajustes.

## Como funciona, em detalhe

<details>
<summary><b>Sensores e driver PawnIO</b></summary>

Temperatura, consumo e clock da CPU e ventoinhas precisam do [PawnIO](https://pawnio.eu), de outro autor. O instalador o instala pelo winget (opção marcada) e o app oferece ao abrir enquanto faltar. Mesmo com ele, esses sensores pedem administrador. Os sensores são lidos pelo LibreHardwareMonitor.
</details>

<details>
<summary><b>Gargalo, calculadora e FPS</b></summary>

- A medição (aba Sensores) usa os sensores e o FPS do jogo aberto. Exige administrador.
- A calculadora (Meu PC) é uma **estimativa** pela força relativa das peças, na tabela `src/Folga.Core/pecas.json`. Não prevê FPS. Cada peça traz as notas do PassMark (um núcleo e todos os núcleos nos processadores; G3D e TFLOPS nas placas), e a calculadora sugere as placas e os processadores que combinam. Com o assistente de IA ligado, um botão pede a ela a melhor combinação, mandando só as peças comparadas. As listas aceitam digitar para procurar.
- O **índice de jogos** da tabela é uma estimativa do Folga; as notas do PassMark e a ficha técnica são dados de terceiros. Peças sem nota (alguns Ryzen antigos e o RX 570) ficam sem o número.
- O monitor funciona em jogos em janela ou janela sem borda.
- O histórico de FPS fica em `%AppData%\Folga\fps.jsonl`.
</details>

<details>
<summary><b>Opções gráficas dos jogos</b></summary>

A aba Jogos lista o que a Steam, a Epic e a Riot registram neste PC. O Folga reconhece o formato das opções pelo que está no disco, não pelo nome do jogo: jogos Unreal (`GameUserSettings.ini`), `Config\game.cfg` com seção de desempenho e jogos Unity que guardam no registro o conjunto de opções que ele conhece. O nível recomendado vem do hardware de cada PC (`Maquina.cs`). Mostra como está e como vai ficar, grava só chaves que já existem, recusa com o jogo aberto e guarda os valores originais em `%AppData%\Folga\jogos`. É uma estimativa pelo hardware, não um teste de desempenho.
</details>

<details>
<summary><b>Memória e fechamento de programas</b></summary>

- O ícone da bandeja mostra a RAM em uso; fica laranja a partir de 75% e vermelho a partir de 90% (RAM ou memória reservada).
- Os processos são agrupados pelo programa que os abriu, com RAM própria (working set privado) e reservada (commit).
- `Ctrl+Alt+F9` abre o painel; `Ctrl+Alt+F10` fecha o grupo **sem pedir confirmação**.
- O grupo começa vazio: cada pessoa escolhe entre os apps abertos no próprio PC.
- Primeiro pede para fechar (como o X). Launchers das lojas encontradas são encerrados se continuarem abertos.
- Outros apps só são encerrados à força sem janela visível ou quando você confirma.
</details>

<details>
<summary><b>Cuidados da limpeza</b></summary>

- Apagar pede confirmação e **não passa pela Lixeira**.
- Não limpa cache de app aberto e confere de novo durante a limpeza.
- Não segue junções nem links; ignora arquivos só na nuvem, somente leitura e pastas `.git`.
- Arquivo que mudou depois da análise é mantido.
- Nunca usa como alvo o perfil, Documentos, Área de Trabalho ou pastas de projeto.
- Cada arquivo é apagado pelo próprio "handle" aberto, depois de conferido o caminho real: trocar uma pasta por uma junção no meio da limpeza não desvia a exclusão.
- Como administrador, pasta-base que seja um link é recusada, e nada é executado a partir do caminho de outro processo.
- As regras estão em `CatalogoDeLimpeza.cs`; na dúvida, uma pasta fica de fora. Histórico em `%AppData%\Folga\historico.jsonl`.
</details>

<details>
<summary><b>Rede e DNS</b></summary>

Os ajustes da placa de rede valem só para conexão com fio e dependem do driver: o driver genérico da Microsoft costuma expor poucas opções, e o do fabricante, mais. A placa reinicia a cada mudança (a conexão cai por alguns segundos) e o ganho costuma aparecer em engasgos e quedas, não na média do ping. Exige administrador.

A troca vale para as conexões com fio e Wi-Fi ativas, em IPv4 e IPv6. Antes de trocar, o Folga confere se o servidor responde a partir da sua rede, e guarda o que havia antes para "Voltar como era". Navegadores com DNS seguro próprio continuam usando o deles. Exige administrador.
</details>

<details>
<summary><b>Erros do app</b></summary>

O relatório fica em `%AppData%\Folga\falhas`, sem nome de usuário nem do PC, e só sai se a pessoa enviar ou ligar "Ajudar a melhorar o Folga" em Ajustes.
</details>

## Limitações

- Sem assinatura digital: o Windows avisa na primeira vez.
- A limpeza não cobre Docker nem pastas de build de projetos.

## Para quem desenvolve

C#/WPF, .NET 10 (LTS). Precisa do .NET 10 SDK e do Inno Setup 6 (`winget install JRSoftware.InnoSetup`).

```
dotnet test Folga.sln      # testes (usam só pastas temporárias e processos descartáveis)
dotnet run --project src\Folga
.\publicar.ps1             # gera release\ com portátil, instalador, código-fonte e SHA256
```

- **Versão final:** só pelo botão, em *Actions > Publicar > Run workflow* na `main`, digitando o número (ex.: `1.1.0`).
- **Versão de teste:** o mesmo botão, na branch `pre-release`, com o campo vazio. Nenhum envio publica sozinho.
- Para mandar o app direto a alguém, use `release\Folga-x.y.z-para-amigos.zip`: ele leva o código-fonte e as licenças, como a GPL-3.0 exige (vale mesmo sem cobrar nada).

## Code signing policy

[Política de assinatura](docs/assinatura.md) · [Privacidade](docs/privacidade.txt)

Pedido de assinatura ainda não aprovado: as versões atuais não são assinadas.

## Licença e autoria

Licença GPL-3.0. Criado por [barretojr](https://github.com/barretojr) · https://github.com/barretojr/Folga
