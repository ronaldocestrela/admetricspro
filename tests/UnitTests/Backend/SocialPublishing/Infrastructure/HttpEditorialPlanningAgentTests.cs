using System.Net;
using System.Text;
using System.Text.Json;
using FluentAssertions;
using Microsoft.Extensions.Options;
using SocialPublishing.Application.Options;
using SocialPublishing.Application.Planning.Agent;
using SocialPublishing.Domain;
using SocialPublishing.Domain.Brand;
using SocialPublishing.Domain.Connections;
using SocialPublishing.Domain.Posts;
using SocialPublishing.Infrastructure.Ai;
using UnitTests.Backend.Common;
using Xunit;

namespace UnitTests.Backend.SocialPublishing.Infrastructure;

/// <summary>
/// Testes do adaptador <see cref="HttpEditorialPlanningAgent"/>.
/// </summary>
public sealed class HttpEditorialPlanningAgentTests
{
  private const string ApiKey = "sk-test-key";

  /// <summary>
  /// JSON válido deve virar proposta estruturada.
  /// </summary>
  [Fact]
  public async Task ProposeAsync_ComJsonValido_DeveRetornarProposta()
  {
    var handler = new TestHttpMessageHandler((_, _) => SuccessChatResponse("""
        {"rationale":"Foco em autoridade","slots":[{"local_date":"2026-11-02","pillar":"Authority","platform":"Instagram","format":"FeedImage"}]}
        """));

    var agent = CreateAgent(handler);
    var result = await agent.ProposeAsync(SampleDossier(), CancellationToken.None);

    result.IsSuccess.Should().BeTrue();
    result.Value.Rationale.Should().Contain("autoridade");
    result.Value.Proposal.Slots.Should().HaveCount(1);
  }

  /// <summary>
  /// HTTP 500 retorna PlanAgentFailed.
  /// </summary>
  [Fact]
  public async Task ProposeAsync_ComHttp500_RetornaPlanAgentFailed()
  {
    var handler = new TestHttpMessageHandler((_, _) => new HttpResponseMessage(HttpStatusCode.InternalServerError));
    var agent = CreateAgent(handler);

    var result = await agent.ProposeAsync(SampleDossier(), CancellationToken.None);

    result.IsFailure.Should().BeTrue();
    result.Error.Code.Should().Be(SocialErrors.PlanAgentFailed.Code);
  }

  /// <summary>
  /// Configuração ausente retorna AiConfigurationMissing.
  /// </summary>
  [Fact]
  public async Task ProposeAsync_SemConfiguracao_RetornaAiConfigurationMissing()
  {
    var handler = new TestHttpMessageHandler((_, _) => SuccessChatResponse("{}"));
    var agent = CreateAgent(handler, apiKey: string.Empty);

    var result = await agent.ProposeAsync(SampleDossier(), CancellationToken.None);

    result.IsFailure.Should().BeTrue();
    result.Error.Code.Should().Be(SocialErrors.AiConfigurationMissing.Code);
  }

  /// <summary>
  /// JSON inválido retorna PlanAgentFailed.
  /// </summary>
  [Fact]
  public async Task ProposeAsync_ComJsonInvalido_RetornaPlanAgentFailed()
  {
    var handler = new TestHttpMessageHandler((_, _) => SuccessChatResponse("not-json"));
    var agent = CreateAgent(handler);

    var result = await agent.ProposeAsync(SampleDossier(), CancellationToken.None);

    result.IsFailure.Should().BeTrue();
    result.Error.Code.Should().Be(SocialErrors.PlanAgentFailed.Code);
  }

  private static HttpEditorialPlanningAgent CreateAgent(
    TestHttpMessageHandler handler,
    string apiKey = ApiKey,
    string baseUrl = "https://llm.example/v1/")
  {
    var client = new HttpClient(handler) { BaseAddress = new Uri(baseUrl) };
    var options = Options.Create(new SocialAiOptions
    {
      ApiKey = apiKey,
      BaseUrl = baseUrl,
      Model = "gpt-test",
      Temperature = 0.2,
      MaxTokens = 1200,
      TimeoutSeconds = 30,
    });
    return new HttpEditorialPlanningAgent(client, options);
  }

  private static HttpResponseMessage SuccessChatResponse(string innerJson)
  {
    var payload = JsonSerializer.Serialize(new
    {
      choices = new[]
      {
        new { message = new { content = innerJson } },
      },
    });

    return new HttpResponseMessage(HttpStatusCode.OK)
    {
      Content = new StringContent(payload, Encoding.UTF8, "application/json"),
    };
  }

  private static EditorialPlanningDossier SampleDossier()
  {
    var brand = BrandVoiceProfile.Create(
      Guid.NewGuid(),
      "Tom",
      "Persona",
      ["https://example.com"],
      [],
      EmojiPolicy.Allowed,
      15,
      40,
      20,
      25,
      15).Value;

    return new EditorialPlanningDossier(
      Guid.NewGuid(),
      brand,
      new DateOnly(2026, 11, 2),
      new DateOnly(2026, 11, 6),
      "America/Sao_Paulo",
      5,
      0,
      [OrganicPlatform.Instagram],
      Array.Empty<EditorialPlanningRecentPostDto>());
  }
}