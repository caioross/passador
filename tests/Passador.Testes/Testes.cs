using System.Xml.Linq;
using Passador.Core;

namespace Passador.Testes;

public class AtalhoTestes
{
    [Theory]
    [InlineData("PageDown", "PageDown")]
    [InlineData("Shift+F5", "Shift+F5")]
    [InlineData("ctrl+shift+f5", "Ctrl+Shift+F5")]
    [InlineData("Ctrl++", "Ctrl+Mais")]
    [InlineData(".", "Ponto")]
    [InlineData("Alt+Tab", "Alt+Tab")]
    [InlineData("Win", "Win")]
    public void LeEEscreve(string entrada, string saida) => Assert.Equal(saida, Atalho.Ler(entrada)!.Value.ToString());

    [Fact]
    public void TeclaQueNaoExisteDaNulo() => Assert.Null(Atalho.Ler("Ctrl+Banana"));
}

public class GestosTestes
{
    static MapaBotao Mapa(bool duplo = false, bool segurar = false, ModoSegurar modo = ModoSegurar.UmaVez) => new()
    {
        Toque = Acao.DeTecla("Right"),
        Duplo = duplo ? Acao.DeTecla("End") : null,
        Segurar = segurar ? Acao.DeTecla("Home") : null,
        ModoSegurar = modo,
        RepetirMs = 100,
    };

    static List<Gesto> Rodar(DetectorDeGestos d, params (long t, string acao)[] passos)
    {
        var saida = new List<Gesto>();
        foreach (var (t, a) in passos)
        {
            var ev = a switch { "desce" => d.Apertou("b", t), "sobe" => d.Soltou("b", t), _ => d.Tick(t) };
            saida.AddRange(ev.Select(e => e.Gesto));
        }
        return saida;
    }

    [Fact]
    public void SemDuploNemSegurarDisparaNoApertar()
    {
        var d = new DetectorDeGestos(_ => Mapa());
        Assert.Equal([Gesto.Toque], d.Apertou("b", 0).Select(e => e.Gesto));
        Assert.Empty(d.Soltou("b", 50));
    }

    [Fact]
    public void ComSegurarOToqueSaiNoSoltar()
    {
        var d = new DetectorDeGestos(_ => Mapa(segurar: true));
        Assert.Equal([Gesto.Toque], Rodar(d, (0, "desce"), (80, "sobe"), (200, "tick")));
    }

    [Fact]
    public void SegurarUmaVez()
    {
        var d = new DetectorDeGestos(_ => Mapa(segurar: true)) { SegurarMs = 500 };
        Assert.Equal([Gesto.SegurarInicio, Gesto.SegurarFim], Rodar(d, (0, "desce"), (400, "tick"), (520, "tick"), (900, "tick"), (1000, "sobe"), (1100, "tick")));
    }

    [Fact]
    public void SegurarRepetindo()
    {
        var d = new DetectorDeGestos(_ => Mapa(segurar: true, modo: ModoSegurar.Repetir)) { SegurarMs = 500 };
        var g = Rodar(d, (0, "desce"), (500, "tick"), (600, "tick"), (700, "tick"), (750, "sobe"), (900, "tick"));
        Assert.Equal([Gesto.SegurarInicio, Gesto.SegurarRepete, Gesto.SegurarRepete, Gesto.SegurarFim], g);
    }

    [Fact]
    public void DoisToques()
    {
        var d = new DetectorDeGestos(_ => Mapa(duplo: true)) { DuploMs = 300 };
        Assert.Equal([Gesto.Duplo], Rodar(d, (0, "desce"), (60, "sobe"), (180, "desce"), (240, "sobe"), (700, "tick")));
    }

    [Fact]
    public void UmToqueComDuploLigadoEsperaAJanela()
    {
        var d = new DetectorDeGestos(_ => Mapa(duplo: true)) { DuploMs = 300 };
        Assert.Empty(Rodar(d, (0, "desce"), (60, "sobe"), (300, "tick")));
        Assert.Equal([Gesto.Toque], Rodar(d, (400, "tick")));
    }

    [Fact]
    public void RajadaDeApertaSoltaViraSegurar()
    {
        // clones que, segurados, mandam apertar-soltar a cada 30 ms
        var d = new DetectorDeGestos(_ => Mapa(segurar: true)) { SegurarMs = 500 };
        var passos = new List<(long, string)>();
        for (long t = 0; t < 900; t += 30) { passos.Add((t, "desce")); passos.Add((t + 10, "sobe")); passos.Add((t + 11, "tick")); }
        passos.Add((1100, "tick"));
        var g = Rodar(d, [.. passos]);
        Assert.Equal([Gesto.SegurarInicio, Gesto.SegurarFim], g);
    }

    [Fact]
    public void DoisBotoesJuntos()
    {
        var d = new DetectorDeGestos(_ => Mapa(segurar: true), (a, b) => true);
        Assert.Empty(d.Apertou("a", 0));
        var ev = d.Apertou("b", 40);
        Assert.Single(ev);
        Assert.Equal(Gesto.Combinacao, ev[0].Gesto);
        Assert.Empty(d.Soltou("a", 100).Concat(d.Soltou("b", 110)).Concat(d.Tick(2000)));
    }
}

public class PerfisTestes
{
    static readonly Botao Avancar = new() { Id = "avancar", Papel = "avancar", Envia = ["PageDown"] };

    [Fact]
    public void EscolhePeloProgramaEPeloTitulo()
    {
        var p = PerfisProntos.Todos();
        Assert.Equal("powerpoint", Resolucao.Escolher(p, "POWERPNT.EXE", "Apresentação1").Id);
        Assert.Equal("google-slides", Resolucao.Escolher(p, "chrome", "Aula 3 - Apresentações Google - Google Chrome").Id);
        Assert.Equal("youtube", Resolucao.Escolher(p, "msedge", "Música - YouTube").Id);
        Assert.Equal("pdf-navegador", Resolucao.Escolher(p, "chrome", "manual.pdf - Google Chrome").Id);
        Assert.Equal("pdf", Resolucao.Escolher(p, "Acrobat.exe", "manual.pdf - Adobe Acrobat").Id);
        Assert.Equal(Perfil.IdPadrao, Resolucao.Escolher(p, "notepad", "sem título").Id);
    }

    [Fact]
    public void PdfNoNavegadorNaoMandaCtrlL()
    {
        // Ctrl+L no navegador vai para a barra de endereço: no PDF aberto no navegador o Iniciar manda F11
        var p = PerfisProntos.Todos();
        var b = new Botao { Id = "iniciar", Papel = "iniciar", Envia = ["F5"] };
        var nav = Resolucao.Escolher(p, "msedge", "relatorio.pdf - Microsoft Edge");
        Assert.Equal("F11", Resolucao.MapaEfetivo(p, nav, "x", b)!.Toque!.Tecla);
        var leitor = Resolucao.Escolher(p, "SumatraPDF", "relatorio.pdf");
        Assert.Equal("Ctrl+L", Resolucao.MapaEfetivo(p, leitor, "x", b)!.Toque!.Tecla);
    }

    [Fact]
    public void KeynoteNoNavegadorNaoRecarregaAAba()
    {
        // de fábrica o Iniciar manda F5, que recarrega a aba do iCloud
        var p = PerfisProntos.Todos();
        var b = new Botao { Id = "iniciar", Papel = "iniciar", Envia = ["F5"] };
        var kn = Resolucao.Escolher(p, "chrome", "Aula - Keynote - Google Chrome");
        Assert.Equal("keynote-web", kn.Id);
        Assert.Equal(TipoAcao.Nada, Resolucao.MapaEfetivo(p, kn, "x", b)!.Toque!.Tipo);
    }

    [Fact]
    public void ResumoSoChamaDeNavegadoresAListaDeNavegadores()
    {
        var p = PerfisProntos.Todos();
        Assert.Equal("obs64, obs32 e mais 1", p.First(x => x.Id == "obs").Resumo());
        Assert.Equal("Acrobat, AcroRd32 e mais 4", p.First(x => x.Id == "pdf").Resumo());
        Assert.Equal("navegadores, aba com “.pdf”", p.First(x => x.Id == "pdf-navegador").Resumo());
        Assert.Equal("navegadores, aba com “YouTube”", p.First(x => x.Id == "youtube").Resumo());
        Assert.Equal("POWERPNT", p.First(x => x.Id == "powerpoint").Resumo());
    }

    [Fact]
    public void ConfiguracaoAntigaGanhaOsConsertosSemPerderOQueAPessoaMudou()
    {
        var pasta = Path.Combine(Path.GetTempPath(), "passador-teste-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(pasta);
        var arq = Path.Combine(pasta, "config.json");
        try
        {
            // como a 0.2.0 gravava: versão 1, PDF com a regra do navegador, Keynote sem toque no Iniciar
            var velha = new Configuracao { Versao = 1 };
            velha.Perfis.RemoveAll(x => x.Id == "pdf-navegador");
            velha.Perfis.First(x => x.Id == "pdf").Regras.Add(new Regra { Processos = [.. PerfisProntos.Navegadores], TituloContem = [".pdf"] });
            velha.Perfis.First(x => x.Id == "keynote-web").Mapas[Perfil.ChavePapel("iniciar")].Toque = null;
            velha.Perfis.First(x => x.Id == "powerpoint").Mapas[Perfil.ChavePapel("avancar")].Segurar = Acao.DeTecla("F9");   // mudança dele
            velha.Gravar(arq);

            var c = Configuracao.Ler(arq);
            Assert.Equal(2, c.Versao);
            Assert.Equal("pdf-navegador", Resolucao.Escolher(c.Perfis, "chrome", "a.pdf - Google Chrome").Id);
            Assert.Single(c.Perfis, x => x.Id == "pdf-navegador");
            Assert.Equal(TipoAcao.Nada, c.Perfis.First(x => x.Id == "keynote-web").Mapas[Perfil.ChavePapel("iniciar")].Toque!.Tipo);
            Assert.Equal("F9", c.Perfis.First(x => x.Id == "powerpoint").Mapas[Perfil.ChavePapel("avancar")].Segurar!.Tecla);
            Assert.False(PerfisProntos.Atualizar(c));   // de novo não muda nada
        }
        finally { Directory.Delete(pasta, true); }
    }

    [Fact]
    public void PerfilDesligadoNaoEntra()
    {
        var p = PerfisProntos.Todos();
        p.First(x => x.Id == "powerpoint").Ativo = false;
        Assert.Equal(Perfil.IdPadrao, Resolucao.Escolher(p, "POWERPNT", "").Id);
    }

    [Fact]
    public void OQueOPerfilNaoDizVemDoPadrao()
    {
        var p = PerfisProntos.Todos();
        var padrao = p.First(x => x.Id == Perfil.IdPadrao);
        padrao.Mapas[Perfil.ChavePapel("avancar")] = new MapaBotao { Duplo = Acao.DeTecla("W") };
        var m = Resolucao.MapaEfetivo(p, p.First(x => x.Id == "powerpoint"), "qualquer", Avancar)!;
        Assert.Equal("End", m.Segurar!.Tecla);   // do PowerPoint
        Assert.Equal("W", m.Duplo!.Tecla);        // do Padrão
        Assert.Null(m.Toque);                     // de fábrica
    }

    [Fact]
    public void BotaoDoModeloGanhaDoPapel()
    {
        var p = PerfisProntos.Todos();
        var yt = p.First(x => x.Id == "youtube");
        yt.Mapas[Perfil.ChaveBotao("m", "avancar")] = new MapaBotao { Toque = Acao.DeTecla("Right") };
        Assert.Equal("Right", Resolucao.MapaEfetivo(p, yt, "m", Avancar)!.Toque!.Tecla);
        Assert.Equal("L", Resolucao.MapaEfetivo(p, yt, "outro", Avancar)!.Toque!.Tecla);
    }
}

public class CatalogoTestes
{
    static readonly string Pasta = Path.Combine(AppContext.BaseDirectory, "catalogo");

    [Fact]
    public void TodoModeloTemDesenhoComOsBotoesDele()
    {
        var c = Catalogo.Ler(Path.Combine(Pasta, "modelos.json"));
        Assert.True(c.Modelos.Count >= 15);
        foreach (var m in c.Modelos)
        {
            var svg = Path.Combine(Pasta, "desenhos", m.Desenho + ".svg");
            Assert.True(File.Exists(svg), $"{m.Id}: falta {m.Desenho}.svg");
            var ids = XDocument.Load(svg).Descendants().Select(e => (string?)e.Attribute("data-botao")).Where(x => x is not null).ToHashSet();
            foreach (var b in m.Botoes) Assert.True(ids.Contains(b.Id), $"{m.Id}: o desenho não tem o botão {b.Id}");
            foreach (var b in m.Botoes) foreach (var e in b.Envia) Assert.True(Atalho.Ler(e) is not null, $"{m.Id}/{b.Id}: tecla {e}");
        }
        Assert.Equal(c.Modelos.Count, c.Modelos.Select(m => m.Id).Distinct().Count());
    }

    [Fact]
    public void ReconheceOR400PeloReceptor()
    {
        var c = Catalogo.Ler(Path.Combine(Pasta, "modelos.json"));
        Assert.Equal("logitech-r400", c.Candidatos("046D", "C52D")[0].Id);
        Assert.Equal("norwii-n95", c.Candidatos("3243", "0382")[0].Id);
        Assert.Contains(c.Candidatos("3243", "9999"), m => m.Id == "norwii-n95"); // só o fabricante: palpite
    }

    [Fact]
    public void BotaoQueAlternaF5EEscEhOMesmo()
    {
        var c = Catalogo.Ler(Path.Combine(Pasta, "modelos.json"));
        var r400 = c.PorId("logitech-r400")!;
        Assert.Equal("iniciar", r400.BotaoDoAtalho(Atalho.Ler("F5")!.Value)!.Id);
        Assert.Equal("iniciar", r400.BotaoDoAtalho(Atalho.Ler("Esc")!.Value)!.Id);
        Assert.Equal("tela-preta", r400.BotaoDoAtalho(Atalho.Ler("Ponto")!.Value)!.Id);
    }

    [Fact]
    public void ConfiguracaoIdaEVolta()
    {
        var arq = Path.Combine(Path.GetTempPath(), $"passador-teste-{Guid.NewGuid():N}.json");
        var cfg = new Configuracao();
        cfg.Perfis[0].Mapas[Perfil.ChaveBotao("x", "y")] = new MapaBotao
        {
            Toque = new Acao { Tipo = TipoAcao.Sequencia, Passos = [new Passo { Tipo = TipoPasso.Texto, Valor = "olá" }, new Passo { Tipo = TipoPasso.Espera, Valor = "200" }] },
            ModoSegurar = ModoSegurar.Enquanto,
        };
        cfg.Gravar(arq);
        var lido = Configuracao.Ler(arq);
        File.Delete(arq);
        var m = lido.Perfis[0].Mapas[Perfil.ChaveBotao("x", "y")];
        Assert.Equal(ModoSegurar.Enquanto, m.ModoSegurar);
        Assert.Equal("olá", m.Toque!.Passos![0].Valor);
    }
}

public class CatalogoAmpliadoTestes
{
    static Catalogo Ler() => Catalogo.Ler(Path.Combine(AppContext.BaseDirectory, "catalogo", "modelos.json"));

    [Fact]
    public void QuarentaModelosOuMaisCadaUmComDesenhoProprio()
    {
        var c = Ler();
        Assert.True(c.Modelos.Count >= 40, $"só {c.Modelos.Count} modelos");
        Assert.Equal(c.Modelos.Count, c.Modelos.Select(m => m.Desenho).Distinct().Count());
    }

    [Fact]
    public void DesenhoNaoTemNomeDeMarca()
    {
        var c = Ler();
        var marcas = c.Marcas.Where(m => m.Length > 2 && m != "Genérico").Select(m => m.ToLowerInvariant()).ToList();
        foreach (var m in c.Modelos)
        {
            var svg = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "catalogo", "desenhos", m.Desenho + ".svg")).ToLowerInvariant();
            foreach (var marca in marcas) Assert.False(svg.Contains(marca), $"{m.Desenho}.svg tem o nome {marca}");
        }
    }

    [Fact]
    public void ModeloSemIdDizQueFaltaConfirmar()
    {
        foreach (var m in Ler().Modelos.Where(m => m.Ids.Count == 0 && m.Marca != "Genérico"))
            Assert.True(m.Notas?.Contains("a confirmar", StringComparison.OrdinalIgnoreCase) == true, $"{m.Id} sem VID/PID e sem aviso");
    }
}

public class MigracaoTestes
{
    [Fact]
    public void CopiaAConfiguracaoDoBatutaUmaVezSemApagar()
    {
        var raiz = Path.Combine(Path.GetTempPath(), $"passador-migra-{Guid.NewGuid():N}");
        var antiga = Path.Combine(raiz, "Batuta.Dados");
        var nova = Path.Combine(raiz, "Passador.Dados");
        Directory.CreateDirectory(antiga);
        var cfg = new Configuracao { UltimoModelo = "exbom-laser" };
        cfg.Ajustes.PerfilFixo = "powerpoint";
        cfg.Gravar(Path.Combine(antiga, "config.json"));
        try
        {
            Assert.True(Armazenamento.MigrarDoNomeAntigo(antiga, nova));
            var lido = Configuracao.Ler(Path.Combine(nova, "config.json"));
            Assert.Equal("exbom-laser", lido.UltimoModelo);
            Assert.Equal("powerpoint", lido.Ajustes.PerfilFixo);
            Assert.True(File.Exists(Path.Combine(antiga, "config.json")));            // a antiga fica
            Assert.False(Armazenamento.MigrarDoNomeAntigo(antiga, nova));              // só uma vez
        }
        finally { Directory.Delete(raiz, true); }
    }

    [Fact]
    public void SemNadaAntigoNaoFazNada()
    {
        var raiz = Path.Combine(Path.GetTempPath(), $"passador-migra-{Guid.NewGuid():N}");
        Assert.False(Armazenamento.MigrarDoNomeAntigo(Path.Combine(raiz, "a"), Path.Combine(raiz, "b")));
        Assert.False(Directory.Exists(Path.Combine(raiz, "b")));
    }

    [Fact]
    public void ConfiguracaoAntigaSemPerfilFixoFicaAutomatica()
    {
        var arq = Path.Combine(Path.GetTempPath(), $"passador-teste-{Guid.NewGuid():N}.json");
        File.WriteAllText(arq, """{ "versao": 1, "ajustes": { "duploToqueMs": 300 } }""");
        try { Assert.Null(Configuracao.Ler(arq).Ajustes.PerfilFixo); }
        finally { File.Delete(arq); }
    }
}

public class ReceptorCompartilhadoTestes
{
    [Fact]
    public void ReceptorBoltSoViraSpotlightSeONomeDisser()
    {
        var c = Catalogo.Ler(Path.Combine(AppContext.BaseDirectory, "catalogo", "modelos.json"));
        Assert.Null(c.Reconhecer("046D", "C548", nomeDePassador: false));            // teclado num receptor Bolt: não toca
        Assert.Equal("logitech-spotlight-2", c.Reconhecer("046D", "C548", true)!.Id);
        Assert.Equal("logitech-r400", c.Reconhecer("046D", "C52D", false)!.Id);      // receptor só de passador
    }
}
