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
            await Task.Delay(2500);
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

            AbaMeuPc.IsChecked = true;
            await PagMeuPc.Carregar();
            await Task.Delay(3000);
            Foto("18-meu-pc");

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
            teclas.Measure(new System.Windows.Size(900, 600));
            teclas.Arrange(new Rect(teclas.DesiredSize));
            Salvar(teclas, "8-teclas");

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
