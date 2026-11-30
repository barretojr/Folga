using System.Windows;
using System.Windows.Controls;
using Folga.Core;
using Orientation = System.Windows.Controls.Orientation;

namespace Folga;

public sealed class CartaoIa : System.Windows.Controls.UserControl
{
    private readonly StackPanel _lista = new();
    private readonly TextBlock _status = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0) };

    public CartaoIa()
    {
        var tudo = new StackPanel();
        tudo.Children.Add(new TextBlock { Text = "Inteligência artificial", Style = Pecas.Estilo("Label") });
        tudo.Children.Add(Pecas.Texto("Ligue o Folga à IA que você já usa e peça: \"analise meu PC\". Ela só lê: peças, uso, discos, inicialização, jogos, FPS, rede e otimizações. O que ela ler vai para a empresa dona da IA, sem o nome do usuário e do computador."));
        tudo.Children.Add(_lista);

        var botoes = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 12, 0, 0) };
        botoes.Children.Add(Pecas.Botao("Exportar diagnóstico", async () => await Exportar(salvar: true)));
        var copiar = Pecas.Botao("Copiar diagnóstico", async () => await Exportar(salvar: false));
        copiar.Margin = new Thickness(8, 0, 0, 0);
        botoes.Children.Add(copiar);
        tudo.Children.Add(botoes);
        tudo.Children.Add(_status);
        Content = new Border { Style = Pecas.Estilo("CardBorder"), Margin = new Thickness(0, 0, 0, 12), Child = tudo };
    }

    public void Mostrar()
    {
        _lista.Children.Clear();
        var comando = ConexaoComIa.ComandoPara(Environment.ProcessPath!);
        foreach (var cliente in ConexaoComIa.Clientes())
        {
            bool instalado = ConexaoComIa.Instalado(cliente), conectado = ConexaoComIa.Conectado(cliente);
            var botoes = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            if (cliente.Formato != FormatoDeIa.Comando && (instalado || conectado))
                botoes.Children.Add(Pecas.Botao(conectado ? "Desconectar" : "Conectar", () => Mudar(cliente, comando, conectado), forte: !conectado));
            var copiar = Pecas.Botao(cliente.Formato == FormatoDeIa.Comando ? "Copiar comando" : "Copiar trecho", () =>
                Copiar(ConexaoComIa.Trecho(cliente, comando), cliente.Formato == FormatoDeIa.Comando
                    ? "Copiado. Cole num terminal e aperte Enter."
                    : $"Copiado. Cole em {cliente.Arquivo}."));
            copiar.Margin = new Thickness(8, 0, 0, 0);
            botoes.Children.Add(copiar);

            string situacao = conectado ? "Conectado. Se ela já estava aberta, feche e abra de novo."
                : !instalado ? "Não encontrei neste PC."
                : cliente.Formato == FormatoDeIa.Comando ? "Rode o comando uma vez no terminal."
                : "Encontrado neste PC.";
            _lista.Children.Add(Pecas.Linha(cliente.Nome, situacao, botoes));
        }
    }

    private void Mudar(ClienteDeIa cliente, ComandoDoMcp comando, bool conectado)
    {
        if (!conectado && !Dialogo.Perguntar(Window.GetWindow(this)!, $"Conectar ao {cliente.Nome}?",
                $"O Folga vai se registrar em {cliente.Arquivo}. O arquivo de antes fica guardado ao lado, com o final \".antes-do-folga\".\n\n" +
                "Quando você perguntar sobre o PC, a IA lê os dados e os envia para a empresa dona dela.", "Conectar")) return;
        string? erro = conectado ? ConexaoComIa.Desconectar(cliente) : ConexaoComIa.Conectar(cliente, comando);
        _status.Text = erro ?? (conectado ? $"{cliente.Nome} desconectado." : $"Pronto. No {cliente.Nome}, peça: \"use o Folga e analise meu PC\".");
        Mostrar();
    }

    private void Copiar(string texto, string aviso)
    {
        try { System.Windows.Clipboard.SetText(texto); _status.Text = aviso; }
        catch (System.Runtime.InteropServices.ExternalException) { _status.Text = "A área de transferência está ocupada. Tente de novo."; }
    }

    private async Task Exportar(bool salvar)
    {
        _status.Text = "Lendo o computador…";
        try
        {
            string texto = await Task.Run(RelatorioParaIa.Completo);
            if (!salvar) { Copiar(texto, "Diagnóstico copiado. Cole na conversa com a IA."); return; }
            var onde = new Microsoft.Win32.SaveFileDialog { FileName = "diagnostico-do-pc.md", Filter = "Markdown|*.md" };
            if (onde.ShowDialog(Window.GetWindow(this)) != true) { _status.Text = ""; return; }
            if (!Config.PodeGravar(onde.FileName)) { _status.Text = "Esse caminho é um link; escolha outro."; return; }
            await System.IO.File.WriteAllTextAsync(onde.FileName, texto);
            _status.Text = "Salvo. Anexe o arquivo na conversa com a IA.";
        }
        catch (Exception e) when (e is System.IO.IOException or UnauthorizedAccessException) { _status.Text = "Não consegui salvar: " + e.Message; }
    }
}
