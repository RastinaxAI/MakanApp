using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text.Json;
using MakanApp.Application.Ai;
using MakanApp.Application.Knowledge;
using MakanApp.Domain.Intelligence;
using static MakanApp.Infrastructure.Ai.ScopedWireContract;

namespace MakanApp.Infrastructure.Ai;

public interface IScopedWireEndpoint
{
    bool Ready { get; }
    Task<HttpResponseMessage> PostAsync(ReadOnlyMemory<byte> json, CancellationToken ct);
}

// این مسیر هیچ ورودی عمومی ندارد. تا پذیرش دو تیم به Chat و SSE عمومی متصل نمی‌شود.
public sealed class ScopedWireClient(ScopedLearningSourceService sources, IScopedWireEndpoint endpoint)
{
    public async IAsyncEnumerable<ScopedWireResponse> ExchangeAsync(Guid user, Guid session, ScopedLearningSourceKind kind,
        IReadOnlyCollection<KnowledgeSourceVersion> selection, string question, bool stream,
        [EnumeratorCancellation] CancellationToken ct)
    {
        if (!endpoint.Ready) throw AiSourceSelection.Error(AiServiceErrorCodes.FeatureDisabled);
        if (string.IsNullOrWhiteSpace(question) || AiConversationTurn.CharacterCount(question) > AiConversationTurn.MaximumUserCharacters)
            throw AiSourceSelection.Error(AiSourceErrorCodes.Invalid);

        var snapshot = await sources.PrepareAsync(user, session, kind, selection, ct);
        var authority = Map(snapshot);
        var correlation = Guid.NewGuid();
        var length = 0;
        WireEvidence[] evidence = [];
        for (var sequence = 0; sequence <= MaxFrames; sequence++)
        {
            var operation = sequence switch { 0 => "prepare", 1 => "consume", _ => "next" };
            var binding = new WireBinding(ScopedWireContract.Version, correlation, Guid.NewGuid(), stream ? "stream" : "chat",
                operation, sequence, snapshot.Read.AuthorizationRevision, snapshot.Read.ContentRevision, snapshot.SnapshotRevision);
            var bytes = Encode(new(binding, authority, sequence == 1 ? question : null, evidence));
            // مرحلهٔ اول فقط آمادگی ایندکس را می‌سنجد. پیش از مصرف یا درخواست قطعهٔ بعدی مجوز مجدداً از SQL خوانده می‌شود.
            if (sequence > 0) await sources.RevalidateAsync(user, session, snapshot, ct);
            ct.ThrowIfCancellationRequested();
            var response = await SendAsync(bytes, binding, ct);
            if (response.Binding != binding) throw Invalid();
            if (sequence == 0)
            {
                if (response.State != "ready" || response.Text is not null) throw Invalid();
                ValidateEvidence(authority, response.Evidence);
                evidence = response.Evidence;
                continue;
            }

            if (!evidence.SequenceEqual(response.Evidence) || string.IsNullOrEmpty(response.Text) ||
                response.State != "done" && !(stream && response.State == "delta" && sequence < MaxFrames))
                throw Invalid();
            length += AiConversationTurn.CharacterCount(response.Text);
            if (length > AiConversationTurn.MaximumAssistantCharacters) throw Invalid();
            await sources.RevalidateAsync(user, session, snapshot, ct);
            ct.ThrowIfCancellationRequested();
            yield return response;
            if (response.State == "done") yield break;
        }
    }

    private async Task<ScopedWireResponse> SendAsync(byte[] payload, WireBinding binding, CancellationToken ct)
    {
        try
        {
            using var response = await endpoint.PostAsync(payload, ct);
            var content = response.Content;
            if (content.Headers.ContentLength > MaxBytes ||
                !string.Equals(content.Headers.ContentType?.MediaType, "application/json", StringComparison.OrdinalIgnoreCase))
                throw Invalid();
            var bytes = await content.ReadAsByteArrayAsync(ct);
            if (bytes.Length is 0 or > MaxBytes) throw Invalid();
            if (response.StatusCode == System.Net.HttpStatusCode.OK) return Decode<ScopedWireResponse>(bytes);
            var error = Decode<ScopedWireError>(bytes);
            if (error.Version != ScopedWireContract.Version || error.CorrelationId != binding.CorrelationId || error.RequestId != binding.RequestId)
                throw Invalid();
            throw AiSourceSelection.Error(((int)response.StatusCode, error.Code) switch
            {
                (400, "invalid_contract") => AiSourceErrorCodes.Invalid,
                (403, "invalid_peer") => AiServiceErrorCodes.ServiceForbidden,
                (403, "invalid_principal" or "unauthorized_scope" or "invalid_grant" or "revoked_authority") => AiSourceErrorCodes.NotAllowed,
                (404, "source_missing") => AiSourceErrorCodes.NotFound,
                (409, "expired_authority" or "revision_mismatch" or "snapshot_mismatch") => AiSourceErrorCodes.ContextMismatch,
                (409, "replay") => AiSourceErrorCodes.OperationConflict,
                (409, "source_not_ready" or "index_version_mismatch" or "invalid_provenance" or "incomplete_snapshot") => AiSourceErrorCodes.NotReady,
                (504, "timeout") => AiServiceErrorCodes.ServiceTimeout,
                (503, "service_unavailable") => AiServiceErrorCodes.ServiceUnavailable,
                _ => AiServiceErrorCodes.ResponseInvalid
            });
        }
        catch (JsonException) { throw Invalid(); }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw AiSourceSelection.Error(AiServiceErrorCodes.ServiceTimeout);
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or CryptographicException or InvalidOperationException)
        {
            throw AiSourceSelection.Error(AiServiceErrorCodes.ServiceUnavailable);
        }
    }
}
