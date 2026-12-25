using Agents.Domain;
using Agents.Domain.Runs;
using BuildingBlocks.Domain.Primitives;
using FluentAssertions;

namespace UnitTests.Backend.Agents.Domain;

/// <summary>
/// Testes unitários da máquina de estados de <see cref="AgentRun"/>.
/// </summary>
public sealed class AgentRunTests
{
    private static readonly Guid WorkspaceId = Guid.Parse("7c9e6679-7425-40de-944b-e07fc1f90ae7");
    private static readonly Guid CorrelationId = Guid.Parse("3fa85f64-5717-4562-b3fc-2c963f66afa6");
    private const string IdempotencyKey = "workspace:seo:input-hash";

    /// <summary>
    /// Valida que a fila inicia a execução em <see cref="AgentRunStatus.Queued"/> com os dados informados.
    /// </summary>
    [Fact]
    public void Queue_ComDadosValidos_DeveIniciarEmQueued()
    {
        var result = AgentRun.Queue(WorkspaceId, AgentKind.Strategist, IdempotencyKey, CorrelationId);

        result.IsSuccess.Should().BeTrue();
        result.Value.Id.Should().NotBe(Guid.Empty);
        result.Value.WorkspaceId.Should().Be(WorkspaceId);
        result.Value.Kind.Should().Be(AgentKind.Strategist);
        result.Value.IdempotencyKey.Should().Be(IdempotencyKey);
        result.Value.CorrelationId.Should().Be(CorrelationId);
        result.Value.Status.Should().Be(AgentRunStatus.Queued);
        result.Value.Attempt.Should().Be(1);
        result.Value.FailureCode.Should().BeNull();
        result.Value.FailureDescription.Should().BeNull();
        result.Value.QueuedAtUtc.Kind.Should().Be(DateTimeKind.Utc);
    }

    /// <summary>
    /// Valida que a fila grava a tentativa informada quando ela é positiva.
    /// </summary>
    [Fact]
    public void Queue_ComTentativaInformada_DeveGravarAttempt()
    {
        var result = AgentRun.Queue(WorkspaceId, AgentKind.Seo, IdempotencyKey, CorrelationId, attempt: 3);

        result.IsSuccess.Should().BeTrue();
        result.Value.Attempt.Should().Be(3);
        result.Value.Status.Should().Be(AgentRunStatus.Queued);
    }

    /// <summary>
    /// Valida que tentativa menor que 1 não cria execução.
    /// </summary>
    [Fact]
    public void Queue_ComTentativaMenorQueUm_DeveRetornarInvalidTransition()
    {
        var result = AgentRun.Queue(WorkspaceId, AgentKind.Seo, IdempotencyKey, CorrelationId, attempt: 0);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(AgentsErrors.InvalidTransition.Code);
        result.Error.Type.Should().Be(ErrorType.Conflict);
    }

    /// <summary>
    /// Valida a composição da chave idempotente a partir do workspace, do kind e do hash.
    /// </summary>
    [Fact]
    public void IdempotencyKey_ComHashValido_DeveMontarChave()
    {
        var result = AgentRunIdempotencyKey.Create(WorkspaceId, AgentKind.Seo, "  abc123  ");

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be($"{WorkspaceId:D}:Seo:abc123");
    }

    /// <summary>
    /// Valida que hash vazio, com separador ou longo demais fica fora do contrato.
    /// </summary>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("ab:c")]
    public void IdempotencyKey_ComHashInvalido_DeveFalhar(string? inputHash)
    {
        var result = AgentRunIdempotencyKey.Create(WorkspaceId, AgentKind.PaidMeta, inputHash);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(AgentsErrors.IdempotencyKeyInvalid.Code);
        result.Error.Type.Should().Be(ErrorType.Validation);
    }

    /// <summary>
    /// Valida o teto de 128 caracteres do hash de entrada.
    /// </summary>
    [Fact]
    public void IdempotencyKey_ComHashLongoDemais_DeveFalhar()
    {
        var result = AgentRunIdempotencyKey.Create(WorkspaceId, AgentKind.Seo, new string('a', 129));

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(AgentsErrors.IdempotencyKeyInvalid.Code);
    }

    /// <summary>
    /// Valida que workspace vazio recusa a chave antes de olhar o hash.
    /// </summary>
    [Fact]
    public void IdempotencyKey_ComWorkspaceVazio_DeveRetornarWorkspaceRequired()
    {
        var result = AgentRunIdempotencyKey.Create(Guid.Empty, AgentKind.Seo, "abc123");

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(AgentsErrors.WorkspaceRequired.Code);
    }

    /// <summary>
    /// Valida que workspace vazio recusa a fila.
    /// </summary>
    [Fact]
    public void Queue_ComWorkspaceVazio_DeveRetornarWorkspaceRequired()
    {
        var result = AgentRun.Queue(Guid.Empty, AgentKind.Seo, IdempotencyKey, CorrelationId);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(AgentsErrors.WorkspaceRequired.Code);
        result.Error.Type.Should().Be(ErrorType.Validation);
    }

    /// <summary>
    /// Valida que <see cref="AgentRun.MarkRunning"/> só parte de <see cref="AgentRunStatus.Queued"/>.
    /// </summary>
    [Fact]
    public void MarkRunning_APartirDeQueued_DeveIrParaRunning()
    {
        var run = QueueRun();

        var result = run.MarkRunning();

        result.IsSuccess.Should().BeTrue();
        run.Status.Should().Be(AgentRunStatus.Running);
    }

    /// <summary>
    /// Valida que <see cref="AgentRun.MarkRunning"/> fora de <see cref="AgentRunStatus.Queued"/> não muda o estado.
    /// </summary>
    [Theory]
    [InlineData(AgentRunStatus.Running)]
    [InlineData(AgentRunStatus.Succeeded)]
    [InlineData(AgentRunStatus.Failed)]
    public void MarkRunning_ForaDeQueued_DeveRetornarInvalidTransition(AgentRunStatus status)
    {
        var run = RunIn(status);
        var failureCode = run.FailureCode;

        var result = run.MarkRunning();

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(AgentsErrors.InvalidTransition.Code);
        result.Error.Type.Should().Be(ErrorType.Conflict);
        run.Status.Should().Be(status);
        run.FailureCode.Should().Be(failureCode);
    }

    /// <summary>
    /// Valida que <see cref="AgentRun.Complete"/> só parte de <see cref="AgentRunStatus.Running"/>.
    /// </summary>
    [Fact]
    public void Complete_APartirDeRunning_DeveIrParaSucceeded()
    {
        var run = RunningRun();

        var result = run.Complete();

        result.IsSuccess.Should().BeTrue();
        run.Status.Should().Be(AgentRunStatus.Succeeded);
        run.FailureCode.Should().BeNull();
        run.FailureDescription.Should().BeNull();
    }

    /// <summary>
    /// Valida que <see cref="AgentRun.Fail"/> só parte de <see cref="AgentRunStatus.Running"/> e grava o erro.
    /// </summary>
    [Fact]
    public void Fail_APartirDeRunning_DeveIrParaFailedEGravarErro()
    {
        var run = RunningRun();
        var error = Error.Failure("Agents.ProposalInvalid", "O payload da proposta veio vazio.");

        var result = run.Fail(error);

        result.IsSuccess.Should().BeTrue();
        run.Status.Should().Be(AgentRunStatus.Failed);
        run.FailureCode.Should().Be(error.Code);
        run.FailureDescription.Should().Be(error.Description);
    }

    /// <summary>
    /// Valida que <see cref="AgentRun.Complete"/> fora de <see cref="AgentRunStatus.Running"/> não muda o estado.
    /// </summary>
    [Theory]
    [InlineData(AgentRunStatus.Queued)]
    [InlineData(AgentRunStatus.Failed)]
    public void Complete_ForaDeRunning_DeveRetornarInvalidTransition(AgentRunStatus status)
    {
        var run = RunIn(status);
        var failureCode = run.FailureCode;
        var failureDescription = run.FailureDescription;

        var result = run.Complete();

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(AgentsErrors.InvalidTransition.Code);
        run.Status.Should().Be(status);
        run.FailureCode.Should().Be(failureCode);
        run.FailureDescription.Should().Be(failureDescription);
    }

    /// <summary>
    /// Valida que <see cref="AgentRun.Fail"/> fora de <see cref="AgentRunStatus.Running"/> não grava erro novo.
    /// </summary>
    [Theory]
    [InlineData(AgentRunStatus.Queued)]
    [InlineData(AgentRunStatus.Succeeded)]
    public void Fail_ForaDeRunning_DeveRetornarInvalidTransition(AgentRunStatus status)
    {
        var run = RunIn(status);
        var replacement = Error.Failure("Agents.QuotaExceeded", "Cota estourada.");

        var result = run.Fail(replacement);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(AgentsErrors.InvalidTransition.Code);
        run.Status.Should().Be(status);
        run.FailureCode.Should().BeNull();
        run.FailureDescription.Should().BeNull();
    }

    /// <summary>
    /// Valida que uma segunda conclusão de sucesso não altera a execução já sucedida.
    /// </summary>
    [Fact]
    public void Complete_SegundaVezEmSucceeded_DeveSerIdempotente()
    {
        var run = RunningRun();
        run.Complete().IsSuccess.Should().BeTrue();

        var second = run.Complete();

        second.IsSuccess.Should().BeTrue();
        run.Status.Should().Be(AgentRunStatus.Succeeded);
        run.FailureCode.Should().BeNull();
        run.FailureDescription.Should().BeNull();
    }

    /// <summary>
    /// Valida que uma segunda falha conserva o erro da primeira conclusão.
    /// </summary>
    [Fact]
    public void Fail_SegundaVezEmFailed_DeveConservarErroOriginal()
    {
        var run = RunningRun();
        var original = Error.Failure("Agents.ProposalInvalid", "O payload da proposta veio vazio.");
        var replacement = Error.Failure("Agents.QuotaExceeded", "Cota estourada.");
        run.Fail(original).IsSuccess.Should().BeTrue();

        var second = run.Fail(replacement);

        second.IsSuccess.Should().BeTrue();
        run.Status.Should().Be(AgentRunStatus.Failed);
        run.FailureCode.Should().Be(original.Code);
        run.FailureDescription.Should().Be(original.Description);
    }

    private static AgentRun QueueRun()
    {
        var result = AgentRun.Queue(WorkspaceId, AgentKind.Seo, IdempotencyKey, CorrelationId);
        result.IsSuccess.Should().BeTrue();
        return result.Value;
    }

    private static AgentRun RunningRun()
    {
        var run = QueueRun();
        run.MarkRunning().IsSuccess.Should().BeTrue();
        return run;
    }

    private static AgentRun RunIn(AgentRunStatus status)
    {
        var run = QueueRun();
        switch (status)
        {
            case AgentRunStatus.Queued:
                return run;
            case AgentRunStatus.Running:
                run.MarkRunning().IsSuccess.Should().BeTrue();
                return run;
            case AgentRunStatus.Succeeded:
                run.MarkRunning().IsSuccess.Should().BeTrue();
                run.Complete().IsSuccess.Should().BeTrue();
                return run;
            case AgentRunStatus.Failed:
                run.MarkRunning().IsSuccess.Should().BeTrue();
                run.Fail(Error.Failure("Agents.ProposalInvalid", "O payload da proposta veio vazio.")).IsSuccess.Should().BeTrue();
                return run;
            default:
                throw new ArgumentOutOfRangeException(nameof(status), status, "Status de teste não mapeado.");
        }
    }
}
