// Só existe na compilação de depuração: gera imagens das abas para conferir o visual. Não apaga nem fecha nada.
#if DEBUG
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Folga;

public partial class MainWindow
{
    public async Task PercorrerAbasAsync()
    {
        AbaLimpeza.IsChecked = true;
        await AnalisarAsync();
        await Task.Delay(300);
        AbaEspaco.IsChecked = true;
        await MedirAsync(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Temp"));
        AbaInicio.IsChecked = true;
        AbaAjustes.IsChecked = true;
        AbaPainel.IsChecked = true;
        AbaMemoria.IsChecked = true;
        await Task.Delay(300);
    }

    public async Task CapturarAsync(string destino)
    {
        try
        {
            Directory.CreateDirectory(destino);
            // Fora da área visível, sem barra de tarefas e sem tomar o foco.
            (WindowStartupLocation, Left, Top, ShowInTaskbar, ShowActivated) = (WindowStartupLocation.Manual, -20000, 0, false, false);
            Show();
            await Task.Delay(7000);
            Foto("0-painel");
            PagPainel.Editar(true);
            await Task.Delay(2500);
            Foto("0b-painel-editando");
            PagPainel.Editar(false);
            AbaMemoria.IsChecked = true;
            await Task.Delay(1500);
            Foto("1-memoria");

            AbaLimpeza.IsChecked = true;
            await AnalisarAsync();
            await Task.Delay(500);
            Foto("2-limpeza");
            Ocupado(true);            // como fica durante a limpeza
            await Task.Delay(300);
            Foto("3-limpando");
            Ocupado(false);

            AbaSensores.IsChecked = true;
            await Task.Delay(9000);
            Foto("4-sensores");

            AbaJogos.IsChecked = true;
            await PagJogos.Carregar();
            await Task.Delay(500);
            Foto("5-jogos");

            AbaOtimizar.IsChecked = true;
            await Task.Delay(6000);
            Foto("6-otimizar");

            AbaRede.IsChecked = true;
            await PagRede.Atualizar();
            await Task.Delay(500);
            Foto("17-rede");

            AbaAssistente.IsChecked = true;
            await Task.Delay(800);
            Foto("19-assistente");

            AbaMeuPc.IsChecked = true;
            await PagMeuPc.Carregar();
            await Task.Delay(3000);
            Foto("18-meu-pc");

            AbaDiagnostico.IsChecked = true;
            await Task.Delay(20000);
            Foto("21-diagnostico");

            AbaApps.IsChecked = true;
            await Task.Delay(500);
            Foto("9-apps");
            AbaFerramentas.IsChecked = true;
            await Task.Delay(500);
            Foto("10-ferramentas");

            var dialogo = Dialogo.Criar(null, "Apagar 4,7 GB?", "• Cache de shaders do DirectX (1,7 GB)\n• Arquivos temporários antigos (1,3 GB)\n\nOs arquivos são apagados de vez, sem passar pela Lixeira.", "Apagar");
            dialogo.WindowStartupLocation = WindowStartupLocation.Manual;
            (dialogo.Left, dialogo.Top, dialogo.ShowActivated) = (-20000, 0, false);
            dialogo.Show();
            await Task.Delay(500);
            Salvar((FrameworkElement)dialogo.Content, "7-dialogo");
            dialogo.Close();

            // Com servidor de mentira, para a etapa de telemetria também aparecer; grava em outro arquivo, nunca no config.json de verdade.
            var fotoConfig = new Folga.Core.Config { ServidorDeTelemetria = "https://exemplo.invalid" };
            var assistente = new AssistenteInicial(_app, null, fotoConfig, Path.Combine(Path.GetTempPath(), "folga-foto-config.json"))
            {
                WindowStartupLocation = WindowStartupLocation.Manual, Left = -20000, Top = 0, ShowActivated = false,
            };
            assistente.Show();
            for (int etapa = 0; etapa < assistente.Etapas; etapa++)
            {
                assistente.Ir(etapa);
                await Task.Delay(400);
                Salvar((FrameworkElement)assistente.Content, $"20-assistente-{etapa + 1}");
            }
            assistente.Close();

            var teclas = new System.Windows.Controls.WrapPanel { Width = 900 };
            foreach (var tipo in Teclas.Tipos)
            {
                var png = Teclas.Desenhar(tipo, _app)!;
                var img = new BitmapImage();
                img.BeginInit();
                img.StreamSource = new MemoryStream(Convert.FromBase64String(png[(png.IndexOf(',') + 1)..]));
                img.EndInit();
                teclas.Children.Add(new System.Windows.Controls.Image { Source = img, Width = 140, Height = 140, Margin = new Thickness(5) });
            }
            teclas.Measure(new System.Windows.Size(900, 900));
            teclas.Arrange(new Rect(teclas.DesiredSize));
            Salvar(teclas, "8-teclas");

            AbaInicio.IsChecked = true;
            await Task.Delay(1000);
            Foto("14-inicio");

            var andamento = new Andamento(this, "Limpando") { ShowActivated = false, WindowStartupLocation = WindowStartupLocation.Manual, Left = -20000, Top = 0 };
            andamento.Passo("Cache do Google Chrome (1,2 GB)").Text = "limpando…";
            andamento.Passo("Temporários do seu usuário (300 MB)");
            andamento.Ler = () => (0.4, "Cache do Google Chrome · 400 de 1.000 arquivos");
            andamento.Show();
            await Task.Delay(2000);
            Salvar((FrameworkElement)andamento.Content, "15-andamento");
            andamento.Terminar("Liberados 1,5 GB.");
            andamento.Close();

            var mostruario = new Window
            {
                Content = Mostruario(), Width = 620, SizeToContent = SizeToContent.Height, Background = Background, Foreground = Foreground,
                FontFamily = FontFamily, ShowActivated = false, ShowInTaskbar = false,
                WindowStartupLocation = WindowStartupLocation.Manual, Left = -20000, Top = 0,
            };
            mostruario.Show();
            await Task.Delay(800);
            Salvar((FrameworkElement)mostruario.Content, "16-controles");
            mostruario.Close();

            AbaAjustes.IsChecked = true;
            await Task.Delay(500);
            Foto("11-ajustes");
            PagAjustes.ScrollToEnd();
            await Task.Delay(300);
            Foto("13-sobre");
            AbaEspaco.IsChecked = true;
            await Task.Delay(500);
            Foto("12-espaco");
        }
        catch (Exception e) { File.WriteAllText(Path.Combine(destino, "erro.txt"), e.ToString()); }
        finally { System.Windows.Application.Current.Shutdown(); }

        static FrameworkElement Mostruario()
        {
            var tudo = new System.Windows.Controls.StackPanel { Margin = new Thickness(20) };
            System.Windows.Controls.StackPanel Fila(params UIElement[] itens)
            {
                var fila = new System.Windows.Controls.StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 14) };
                foreach (var item in itens)
                {
                    if (item is FrameworkElement elemento) elemento.Margin = new Thickness(0, 0, 12, 0);
                    fila.Children.Add(item);
                }
                tudo.Children.Add(fila);
                return fila;
            }

            Fila(new System.Windows.Controls.Button { Content = "Botão", Style = Pecas.Estilo("Botao") },
                 new System.Windows.Controls.Button { Content = "Desligado", Style = Pecas.Estilo("Botao"), IsEnabled = false },
                 new System.Windows.Controls.Button { Content = "Forte", Style = Pecas.Estilo("BotaoForte") },
                 new System.Windows.Controls.Button { Content = "Forte desligado", Style = Pecas.Estilo("BotaoForte"), IsEnabled = false },
                 new System.Windows.Controls.Button { Content = "Um link", Style = Pecas.Estilo("Link") });
            Fila(new System.Windows.Controls.CheckBox { Content = "Marcado", IsChecked = true },
                 new System.Windows.Controls.CheckBox { Content = "Desmarcado" },
                 new System.Windows.Controls.CheckBox { Content = "Desligado", IsChecked = true, IsEnabled = false },
                 new System.Windows.Controls.CheckBox { IsChecked = true });
            Fila(new System.Windows.Controls.TextBox { Text = "Ctrl+Alt+F9", Width = 200 },
                 new System.Windows.Controls.RadioButton { Content = "0,5 s", Style = Pecas.Estilo("Segmento"), GroupName = "m" },
                 new System.Windows.Controls.RadioButton { Content = "1 s", Style = Pecas.Estilo("Segmento"), GroupName = "m", IsChecked = true });
            Fila(new System.Windows.Controls.RadioButton { Content = "Escolhida", Tag = "\uE950", Style = Pecas.Estilo("Lateral"), GroupName = "l", IsChecked = true, Width = 180 },
                 new System.Windows.Controls.RadioButton { Content = "Outra", Tag = "\uE74D", Style = Pecas.Estilo("Lateral"), GroupName = "l", Width = 180 });
            foreach (var valor in new[] { 0.0, 0.35, 1.0 })
                tudo.Children.Add(new System.Windows.Controls.ProgressBar { Style = Pecas.Estilo("Barra"), Value = valor, Margin = new Thickness(0, 0, 0, 8) });
            var lista2 = new System.Windows.Controls.ComboBox { Width = 220, ItemsSource = new[] { "Ryzen 5 3600", "Core i5-12400" }, SelectedIndex = 0, HorizontalAlignment = System.Windows.HorizontalAlignment.Left };
            tudo.Children.Add(lista2);
            tudo.Children.Add(new System.Windows.Controls.Slider { Minimum = 0, Maximum = 4, Value = 1, Margin = new Thickness(0, 8, 0, 8) });
            tudo.Children.Add(new System.Windows.Controls.Expander { Header = "Aberto", IsExpanded = true, Content = Pecas.Texto("Conteúdo visível.") });
            tudo.Children.Add(new System.Windows.Controls.Expander { Header = "Fechado", Content = Pecas.Texto("Escondido.") });
            var lista = new System.Windows.Controls.ListBox { Height = 140, ItemContainerStyle = Pecas.Estilo("Linha"), SelectedIndex = 1, Margin = new Thickness(0, 10, 0, 10) };
            for (int i = 1; i <= 20; i++) lista.Items.Add($"Linha {i}");
            tudo.Children.Add(lista);
            tudo.Children.Add(new System.Windows.Controls.ScrollViewer
            {
                HorizontalScrollBarVisibility = System.Windows.Controls.ScrollBarVisibility.Visible,
                VerticalScrollBarVisibility = System.Windows.Controls.ScrollBarVisibility.Disabled,
                Content = new System.Windows.Controls.Border { Width = 1200, Height = 20 },
            });
            return tudo;
        }

        void Foto(string nome) { UpdateLayout(); Salvar((FrameworkElement)Content, nome); }

        void Salvar(FrameworkElement raiz, string nome)
        {
            var visual = new DrawingVisual();
            var area = new Rect(0, 0, raiz.ActualWidth, raiz.ActualHeight);
            using (var dc = visual.RenderOpen())
            {
                dc.DrawRectangle(Background, null, area);
                dc.DrawRectangle(new VisualBrush(raiz), null, area);
            }
            var bmp = new RenderTargetBitmap((int)area.Width, (int)area.Height, 96, 96, PixelFormats.Pbgra32);
            bmp.Render(visual);
            var png = new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(bmp));
            using var arquivo = File.Create(Path.Combine(destino, nome + ".png"));
            png.Save(arquivo);
        }
    }
}
#endif
