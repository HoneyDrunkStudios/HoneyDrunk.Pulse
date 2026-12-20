// Copyright (c) HoneyDrunk Studios. All rights reserved.

using HoneyDrunk.Vault.Abstractions;
using HoneyDrunk.Vault.Models;

namespace HoneyDrunk.Pulse.Tests.Collector;

/// <summary>
/// A secret store over a dictionary the test may change while the host runs.
/// </summary>
/// <param name="secrets">The secrets by name.</param>
internal sealed class DictionarySecretStore(IDictionary<string, string> secrets) : ISecretStore
{
    /// <summary>Gets or sets the name of a secret whose read throws, as it does when Vault is down.</summary>
    public string? Unreadable { get; set; }

    /// <inheritdoc/>
    public Task<SecretValue> GetSecretAsync(SecretIdentifier identifier, CancellationToken cancellationToken = default) =>
        Task.FromResult(new SecretValue(identifier, secrets[identifier.Name], version: null));

    /// <inheritdoc/>
    public Task<VaultResult<SecretValue>> TryGetSecretAsync(SecretIdentifier identifier, CancellationToken cancellationToken = default) =>
        identifier.Name == Unreadable
            ? throw new InvalidOperationException("The fixture's Vault could not be read.")
            : Task.FromResult(secrets.TryGetValue(identifier.Name, out var value)
                ? VaultResult.Success(new SecretValue(identifier, value, version: null))
                : VaultResult.Failure<SecretValue>($"Secret '{identifier.Name}' was not found."));

    /// <inheritdoc/>
    public Task<IReadOnlyList<SecretVersion>> ListSecretVersionsAsync(string secretName, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<SecretVersion>>([]);
}
