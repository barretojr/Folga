<img src="docs/marca.png" width="72" alt="Marca do Folga">

# Folga

Criado por [barretojr](https://github.com/barretojr) · https://github.com/barretojr/Folga

App de bandeja para Windows 10/11 (64 bits): mostra o que está comendo a RAM, fecha launchers de uma vez e limpa
caches com conferência. C#/WPF, .NET 10 (LTS).

## Versões
| | Portátil | Instalada |
|---|---|---|
| Arquivo | `Folga-x.y.z-portatil.exe` | `Folga-x.y.z-instalador.exe` |
| Permissão | usuário comum | administrador |
| Onde fica | onde você quiser | Arquivos de Programas |
| Abrir com o Windows | chave Run | tarefa agendada elevada (sem pedido do UAC) |

A versão instalada ainda limpa `Windows\Temp`, `Windows\SystemTemp` (parados há 7 dias), despejos de travamento
(14 dias) e relatórios de erro de todos os usuários, fecha programas abertos como administrador e muda a
inicialização de todos os usuários. Para Windows Update e Windows antigo há o botão da Limpeza de Disco da Microsoft.

## O que faz
- **Bandeja:** porcentagem de RAM em uso; fica laranja a partir de 75% e vermelha a partir de 90% (RAM ou memória reservada).
- **Memória:** processos agrupados pelo programa que os abriu, com RAM própria (working set privado) e reservada (commit). Fechar um a um ou o grupo.
- **Atalhos globais:** `Ctrl+Alt+F9` abre o painel; `Ctrl+Alt+F10` fecha o grupo **sem pedir confirmação**.
- **Limpeza:** caches de navegadores, de alguns programas e de ferramentas de desenvolvimento, temporários, relatórios de erro
  e downloads que pararam no meio. As regras estão em `CatalogoDeLimpeza.cs`; na dúvida, uma pasta fica de fora.
- **Espaço:** o que ocupa cada unidade ou pasta e os 100 maiores arquivos. Não apaga nada.
- **Inicialização:** liga e desliga o que abre com o Windows.

Não há botão de "limpar RAM": esvaziar o cache do Windows baixa o número por um tempo, mas não resolve falta de memória.

- **Sensores** (LibreHardwareMonitor), **Jogos** (biblioteca, modo jogo, ping) e **Otimizar** (ajustes reversíveis e debloat).
- **Boost**, **reparo do Windows** (DISM, SFC, CHKDSK), **instalar e atualizar apps** (winget) e testes de internet, mouse e monitor.
- **Ulanzi Deck:** plugin em repositório pr\u00f3prio, usando um servidor local com senha.

## Opções gráficas dos jogos
A aba Jogos lista o que a Steam, a Epic e a Riot registram neste PC. O Folga reconhece o formato das opções pelo que
está no disco, não pelo nome do jogo: jogos Unreal (`GameUserSettings.ini`), `Config\game.cfg` com seção de desempenho
e jogos Unity que guardam no registro o conjunto de opções que ele conhece. O nível recomendado vem do
hardware de cada PC (placa NVIDIA, AMD ou Intel, processador, RAM e resolução; `Maquina.cs`). Mostra como está e como vai ficar,
grava só chaves que já existem, recusa com o jogo aberto e guarda os valores originais em `%AppData%\Folga\jogos`.
É uma estimativa pelo hardware, não um teste de desempenho. Cada jogo aparece como pronto, esperando ser aberto uma vez
(o arquivo só é criado aí) ou ainda sem suporte.

## Driver, quadros e erros
- **Driver de vídeo** (Ferramentas e aviso na bandeja): compara com o fabricante na NVIDIA e na AMD e abre a página oficial. Não baixa nem instala.
- **O que limita o jogo** (aba Sensores): mede 3 minutos de jogo e diz se quem segura é a placa de vídeo, o processador, a memória, o calor ou um limite de FPS. Exige administrador.
- **Calculadora de gargalo** (Meu PC): escolha processador, placa de vídeo e RAM e veja o que segura o quê em 1080p, 1440p e 4K. É uma estimativa pela tabela `src/Folga.Core/pecas.json`; não prevê FPS.
- **Monitor de quadros** (`Ctrl+Alt+F11` ou aba Jogos): FPS, 1% low, tempo de quadro e temperaturas por cima de jogos em janela ou janela sem borda. FPS exige administrador. Nada é injetado no jogo.
- **Histórico de FPS** (aba Jogos, desligado até você marcar): guarda o FPS médio e o 1% low de cada jogo, só neste PC. Exige administrador.
- **Erros do app:** o relatório fica em `%AppData%\Folga\falhas`, sem nome de usuário nem do PC, e só sai se a pessoa enviar.

## Driver dos sensores (PawnIO)
Temperatura, consumo e clock da CPU e ventoinhas precisam do [PawnIO](https://pawnio.eu), de outro autor. O instalador o instala
pelo winget (opção marcada) e o app oferece ao abrir enquanto faltar. Mesmo com ele, esses sensores pedem administrador.

## Cuidados ao fechar
- O grupo começa vazio: cada pessoa escolhe entre os apps abertos no próprio PC.
- Primeiro pede para fechar (como o X). Launchers das lojas encontradas são encerrados se continuarem abertos.
- Outros apps só são encerrados à força sem janela visível ou quando você confirma.
- Com um jogo aberto, o launcher da loja dele não é fechado.
- Sistema, Defender, drivers e o Vanguard não aparecem na lista.

## Cuidados ao limpar
- Analisar só lê. Apagar pede confirmação e **não passa pela Lixeira**.
- Não limpa cache de app aberto; confere de novo durante a limpeza.
- Não segue junções nem links; ignora arquivos só na nuvem, somente leitura e pastas `.git`.
- Arquivo que mudou depois da análise é mantido.
- Nunca usa como alvo o perfil, Documentos, Área de Trabalho, pastas de projeto etc.
- Cada arquivo é apagado pelo próprio "handle" aberto, depois de conferido o caminho real: trocar uma pasta
  por uma junção no meio da limpeza não desvia a exclusão.
- Como administrador, pasta-base que seja um link é recusada, e nada é executado a partir do caminho de outro processo.
- Histórico em `%AppData%\Folga\historico.jsonl`.

## Compilar
Precisa do .NET 10 SDK e do Inno Setup 6 (`winget install JRSoftware.InnoSetup`).
```
dotnet test Folga.sln      # testes (usam só pastas temporárias e processos descartáveis)
dotnet run --project src\Folga
.\publicar.ps1             # gera release\ com portátil, instalador, código-fonte e SHA256
```

## Atualização
O app se atualiza pelas releases do GitHub. Veja [docs/atualizacao.md](docs/atualizacao.md).

## Publicar no GitHub
- **Versão final:** só pelo botão, em *Actions > Publicar > Run workflow* na `main`, digitando o número (ex.: `1.1.0`).
- **Versão de teste:** cada envio para a branch `pre-release`.

Detalhes em [docs/atualizacao.md](docs/atualizacao.md).

## Code signing policy
[Política de assinatura](docs/assinatura.md) · [Privacidade](docs/privacidade.txt)

Pedido de assinatura ainda não aprovado: as versões atuais não são assinadas.

## Compartilhar
Para mandar direto a alguém, use `release\Folga-x.y.z-para-amigos.zip`: ele leva o código-fonte e as licenças,
como a GPL-3.0 exige (vale mesmo sem cobrar nada).

## Limitações
- Sem assinatura digital: o Windows avisa na primeira vez.
- A limpeza não cobre Windows Update, Docker, modelos de IA nem pastas de build de projetos.

Licença GPL-3.0.
