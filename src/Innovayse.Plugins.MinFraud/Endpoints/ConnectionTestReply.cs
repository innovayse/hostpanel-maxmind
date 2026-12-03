using System.Text.Json.Serialization;

namespace Innovayse.Plugins.MinFraud.Endpoints;

/// <summary>The answer of the connection test. It never carries a credential or vendor text.</summary>
/// <param name="Ok">Whether minFraud accepted the saved credentials.</param>
/// <param name="Outcome">A stable word: <c>ok</c>, or the failure, for example <c>unauthorized</c>.</param>
public sealed record ConnectionTestReply(
    [property: JsonPropertyName("ok")] bool Ok,
    [property: JsonPropertyName("outcome")] string Outcome);
