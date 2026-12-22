using System.Diagnostics;
using System.Net.Http.Json;

using BuildingBlocks.Observabilidade;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

using OpenTelemetry.Trace;

namespace BuildingBlocks.Tests.Observabilidade;

// Sobe dois servicos de verdade (Kestrel em portas livres) para que o contexto
// do trace atravesse uma chamada HTTP real, como acontece entre Reservas e Catalogo.
[Collection(HttpServersCollection.Name)]
public class TraceDistribuidoTests
{
    [Fact]
    public async Task Requisicao_que_passa_por_dois_servicos_gera_um_unico_trace()
    {
        // Os TracerProviders escutam o processo inteiro, entao um exportador
        // registrado no servico A tambem recebe os spans do servico B.
        var spans = new List<Activity>();

        await using var servicoB = CriarServico("servico-b");
        servicoB.MapGet("/ping", (HttpRequest request) => Results.Ok(request.Headers.TraceParent.ToString()));
        await servicoB.StartAsync();
        var urlB = servicoB.Urls.Single();

        await using var servicoA = CriarServico("servico-a", spans);
        servicoA.MapGet("/chama-b", async (IHttpClientFactory httpClientFactory) =>
            await httpClientFactory.CreateClient().GetFromJsonAsync<string>($"{urlB}/ping"));
        await servicoA.StartAsync();
        var urlA = servicoA.Urls.Single();

        using var cliente = new HttpClient();
        var traceparentRecebidoPorB = await cliente.GetStringAsync($"{urlA}/chama-b");

        await servicoA.StopAsync();
        await servicoB.StopAsync();

        var servidorA = SpanDeServidor(spans, "/chama-b");
        var chamadaDeAParaB = Assert.Single(spans, s => s.Kind == ActivityKind.Client && s.ParentSpanId == servidorA.SpanId);
        var servidorB = SpanDeServidor(spans, "/ping");

        Assert.Equal(servidorA.TraceId, chamadaDeAParaB.TraceId);
        Assert.Equal(servidorA.TraceId, servidorB.TraceId);
        Assert.Equal(chamadaDeAParaB.SpanId, servidorB.ParentSpanId);
        Assert.Contains(servidorA.TraceId.ToHexString(), traceparentRecebidoPorB);
    }

    private static Activity SpanDeServidor(IEnumerable<Activity> spans, string caminho) =>
        Assert.Single(spans, s => s.Kind == ActivityKind.Server && s.GetTagItem("url.path") as string == caminho);

    private static WebApplication CriarServico(string nome, ICollection<Activity>? spans = null)
    {
        var builder = WebApplication.CreateBuilder();
        builder.Configuration["OTEL_SERVICE_NAME"] = nome;
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.SetMinimumLevel(LogLevel.Warning);

        builder.AddObservabilidade();
        builder.Services.AddHttpClient();

        if (spans is not null)
            builder.Services.ConfigureOpenTelemetryTracerProvider(tracing => tracing.AddInMemoryExporter(spans));

        return builder.Build();
    }
}