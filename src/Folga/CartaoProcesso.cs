using System.Windows;
using System.Windows.Controls;
using Folga.Core;
using CheckBox = System.Windows.Controls.CheckBox;

namespace Folga;

internal static class CartaoProcesso
{
    public static Expander Criar(App app, Jogo jogo, bool aberto, Action<bool> lembrar)
    {
        var opcoes = app.Config.ProcessoPorJogo.GetValueOrDefault(jogo.Pasta) ?? new OpcoesDeProcesso();
        var nucleos = ProcessoDoJogo.Nucleos();
        bool temSmt = nucleos.Any(n => System.Numerics.BitOperations.PopCount(n.Mascara) > 1);
        bool temEficientes = nucleos.Select(n => n.Classe).Distinct().Count() > 1;

        void Guardar()
        {
            if (opcoes.MexeNoProcesso || opcoes.Executavel.Length > 0) app.Config.ProcessoPorJogo[jogo.Pasta] = opcoes;
            else app.Config.ProcessoPorJogo.Remove(jogo.Pasta);
            app.Config.Salvar();
            app.LigarAjustesDeProcesso();
        }

        var tudo = new StackPanel { Margin = new Thickness(0, 6, 0, 0) };
        void Opcao(string titulo, string detalhe, bool marcada, bool pode, Action<bool> mudar)
        {
            var caixa = new CheckBox { IsChecked = marcada && pode, IsEnabled = pode, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) };
            caixa.Click += (_, _) => { mudar(caixa.IsChecked == true); Guardar(); };
            tudo.Children.Add(Pecas.Linha(titulo, detalhe, new Border(), caixa));
        }

        Opcao("Liberar o núcleo 0", "Tira o jogo do núcleo mais usado pelo Windows e pelos drivers.",
              opcoes.LivrarNucleoZero, nucleos.Count > 2, v => opcoes.LivrarNucleoZero = v);
        Opcao("Só núcleos físicos (avançado)", temSmt ? "Uma linha por núcleo: mais estável em alguns jogos, menos FPS em outros." : "Seu processador não tem SMT/Hyper-Threading.",
              opcoes.SoFisicos, temSmt, v => opcoes.SoFisicos = v);
        Opcao("Só núcleos de desempenho", temEficientes ? "Deixa os núcleos de eficiência para o resto." : "Seu processador não tem núcleos de eficiência.",
              opcoes.SoDesempenho, temEficientes, v => opcoes.SoDesempenho = v);
        Opcao("Prioridade alta", "Pede ao Windows mais tempo de processador para o jogo.",
              opcoes.PrioridadeAlta, true, v => opcoes.PrioridadeAlta = v);

        string? exe = opcoes.Executavel.Length > 0 ? opcoes.Executavel : ProcessoDoJogo.ExecutavelProvavel(jogo);
        var dedicada = new CheckBox { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0), IsEnabled = exe != null };
        dedicada.IsChecked = exe != null && ProcessoDoJogo.UsaPlacaDedicada(exe);
        var onde = Pecas.Texto(exe ?? "Não achei o programa do jogo. Escolha o .exe.");
        dedicada.Click += (_, _) => { if (exe != null) ProcessoDoJogo.UsarPlacaDedicada(exe, dedicada.IsChecked == true); };
        var trocar = Pecas.Botao("Trocar .exe", () =>
        {
            var janela = new Microsoft.Win32.OpenFileDialog { Filter = "Programa (*.exe)|*.exe", InitialDirectory = jogo.Pasta };
            if (janela.ShowDialog() != true) return;
            exe = opcoes.Executavel = janela.FileName;
            onde.Text = exe;
            dedicada.IsEnabled = true;
            dedicada.IsChecked = ProcessoDoJogo.UsaPlacaDedicada(exe);
            Guardar();
        });
        tudo.Children.Add(Pecas.Linha("Placa de vídeo dedicada", "Para notebooks com duas placas. Fica gravado no Windows.", trocar, dedicada));
        tudo.Children.Add(onde);

        var nota = Pecas.Texto("Não mexe nos arquivos nem na memória do jogo: só diz ao Windows como rodar o processo, enquanto o Folga estiver aberto. Alguns anti-cheats não deixam. O ganho varia; compare com o histórico de FPS.");
        nota.Margin = new Thickness(0, 8, 0, 0);
        tudo.Children.Add(nota);

        var expansor = new Expander { Header = "Processador e placa de vídeo neste jogo", Content = tudo, IsExpanded = aberto, Margin = new Thickness(0, 14, 0, 0) };
        expansor.Expanded += (_, _) => lembrar(true);
        expansor.Collapsed += (_, _) => lembrar(false);
        return expansor;
    }
}
