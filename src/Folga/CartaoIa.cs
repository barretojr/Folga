using System.Windows;
using System.Windows.Controls;
using Folga.Core;
using Orientation = System.Windows.Controls.Orientation;

namespace Folga;

public sealed class CartaoIa : System.Windows.Controls.UserControl
{
    private readonly StackPanel _lista = new();
    private readonly TextBlock _status = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0) };
    private readonly System.Windows.Controls.ComboBox _foco = new()
    {
        ItemsSource = RelatorioParaIa.Focos.Select(f => f.Nome).ToList(), SelectedIndex = 0, Width = 180,
        VerticalAlignment = VerticalAlignment.Center,
    };

    public CartaoIa()
    {
        var tudo = new StackPanel();
        tudo.Children.Add(new TextBlock { Text = "Inteligência artificial", Style = Pecas.Estilo("Label") });
        tudo.Children.Add(Pecas.Texto("Ligue o Folga à IA que você já usa e peça: \"analise meu PC\". Ela só lê: peças, uso, discos, inicialização, jogos, FPS, rede e otimizações. O que ela ler vai para a empresa dona da IA, sem o nome do usuário e do computador."));
        tudo.Children.Add(_lista);

        var botoes = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 12, 0, 0) };
        _foco.Margin = new Thickness(0, 0, 8, 0);
        botoes.Children.Add(_foco);
        botoes.Children.Add(Pecas.Botao("Exportar diagnóstico", async () => await Exportar(salvar: true)));
        var copiar = Pecas.Botao("Copiar diagnóstico", async () => await Exportar(salvar: false));
        copiar.Margin = new Thickness(8, 0, 0, 0);
        botoes.Children.Add(copiar);
        tudo.Children.Add(botoes);
        var economia = Pecas.Texto("Para gastar pouco da sua IA: escolha o assunto, use uma conversa nova e um modelo mais leve. O Folga já manda os problemas analisados.");
        economia.Margin = new Thickness(0, 8, 0, 0);
        tudo.Children.Add(economia);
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
            if (cliente.Formato == FormatoDeIa.Comando && instalado)
                botoes.Children.Add(Pecas.Botao("Conectar", async () => await ConectarClaudeCode(), forte: true));
            else if (cliente.Formato != FormatoDeIa.Comando && (instalado || conectado))
                botoes.Children.Add(Pecas.Botao(conectado ? "Desconectar" : "Conectar", () => Mudar(cliente, comando, conectado), forte: !conectado));
            var copiar = Pecas.Botao(cliente.Formato == FormatoDeIa.Comando ? "Copiar comando" : "Copiar trecho", () =>
                Copiar(ConexaoComIa.Trecho(cliente, comando), cliente.Formato == FormatoDeIa.Comando
                    ? "Copiado. Cole num terminal e aperte Enter."
                    : $"Copiado. Cole em {cliente.Arquivo}."));
            copiar.Margin = new Thickness(8, 0, 0, 0);
            botoes.Children.Add(copiar);

            string situacao = conectado ? "Conectado. Se ela já estava aberta, feche e abra de novo."
                : !instalado ? "Não encontrei neste PC."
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

    private async Task ConectarClaudeCode()
    {
        _status.Text = "Conectando ao Claude Code…";
        _status.Text = await PonteDeIa.ConectarClaudeCode(Environment.ProcessPath!)
                       ?? "Pronto. No Claude Code, peça: \"use o Folga e analise meu PC\".";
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
            var foco = RelatorioParaIa.Focos[Math.Max(0, _foco.SelectedIndex)];
            string texto = await Task.Run(() => RelatorioParaIa.Montar(RetratoDoPc.Ler(), foco));
            string tamanho = $"cerca de {RelatorioParaIa.TokensAproximados(texto):N0} tokens";
            if (!salvar) { Copiar(texto, $"Diagnóstico copiado ({tamanho}). Cole numa conversa nova com a IA."); return; }
            var onde = new Microsoft.Win32.SaveFileDialog { FileName = $"diagnostico-{foco.Id}.md", Filter = "Markdown|*.md" };
            if (onde.ShowDialog(Window.GetWindow(this)) != true) { _status.Text = ""; return; }
            if (!Config.PodeGravar(onde.FileName)) { _status.Text = "Esse caminho é um link; escolha outro."; return; }
            await System.IO.File.WriteAllTextAsync(onde.FileName, texto);
            _status.Text = $"Salvo ({tamanho}). Anexe o arquivo numa conversa nova com a IA.";
        }
        catch (Exception e) when (e is System.IO.IOException or UnauthorizedAccessException) { _status.Text = "Não consegui salvar: " + e.Message; }
    }
}
