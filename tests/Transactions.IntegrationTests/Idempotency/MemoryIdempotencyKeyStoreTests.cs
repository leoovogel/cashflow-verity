using Microsoft.Extensions.Options;
using Transactions.Application.Dtos;
using Transactions.Infrastructure.Idempotency;

namespace Transactions.IntegrationTests.Idempotency;

public class MemoryIdempotencyKeyStoreTests
{
    private const string Fingerprint = "fingerprint-da-venda";
    private const string OtherFingerprint = "fingerprint-de-outra-venda";

    private static readonly TimeSpan Window = TimeSpan.FromSeconds(30);

    private readonly FakeClock _clock = new("2026-08-26T02:00:00Z");
    private readonly MemoryIdempotencyKeyStore _store;

    public MemoryIdempotencyKeyStoreTests() =>
        _store = new MemoryIdempotencyKeyStore(_clock, Options.Create(new IdempotencyOptions { Window = Window }));

    [Fact]
    public async Task First_resolution_issues_a_key_valid_for_the_whole_window()
    {
        var lease = await ResolveAsync(Fingerprint);

        lease.Key.ShouldNotBeNullOrWhiteSpace();
        lease.IssuedAt.ShouldBe(_clock.GetUtcNow());
        lease.ExpiresAt.ShouldBe(_clock.GetUtcNow() + Window);
    }

    [Fact]
    public async Task Same_fingerprint_inside_the_window_keeps_the_same_key()
    {
        var first = await ResolveAsync(Fingerprint);

        _clock.Advance(Window - TimeSpan.FromMilliseconds(1));

        var second = await ResolveAsync(Fingerprint);

        second.Key.ShouldBe(first.Key);
        second.ExpiresAt.ShouldBe(first.ExpiresAt);
    }

    [Fact]
    public async Task The_window_does_not_slide_while_the_payload_repeats()
    {
        var first = await ResolveAsync(Fingerprint);

        _clock.Advance(TimeSpan.FromSeconds(20));
        await ResolveAsync(Fingerprint);

        _clock.Advance(TimeSpan.FromSeconds(11));
        var afterTheWindow = await ResolveAsync(Fingerprint);

        afterTheWindow.Key.ShouldNotBe(first.Key);
    }

    [Fact]
    public async Task Same_fingerprint_after_the_window_gets_a_brand_new_key()
    {
        var first = await ResolveAsync(Fingerprint);

        _clock.Advance(Window);

        var second = await ResolveAsync(Fingerprint);

        second.Key.ShouldNotBe(first.Key);
        second.ExpiresAt.ShouldBe(_clock.GetUtcNow() + Window);
    }

    [Fact]
    public async Task Different_fingerprints_never_share_a_key()
    {
        var sale = await ResolveAsync(Fingerprint);
        var other = await ResolveAsync(OtherFingerprint);

        other.Key.ShouldNotBe(sale.Key);
    }

    [Fact]
    public async Task Concurrent_resolutions_of_the_same_fingerprint_agree_on_one_key()
    {
        var leases = await Task.WhenAll(Enumerable.Range(1, 64).Select(_ => Task.Run(() => ResolveAsync(Fingerprint))));

        leases.Select(lease => lease.Key).Distinct().Count().ShouldBe(1);
    }

    [Fact]
    public async Task Expired_fingerprints_stop_occupying_memory()
    {
        foreach (var index in Enumerable.Range(1, 100))
        {
            await ResolveAsync($"{Fingerprint}-{index}");
        }

        _store.Tracked.ShouldBe(100);

        _clock.Advance(Window);
        await ResolveAsync(Fingerprint);

        _store.Tracked.ShouldBe(1);
    }

    private Task<IdempotencyKeyLease> ResolveAsync(string fingerprint) =>
        _store.ResolveAsync(fingerprint, CancellationToken.None);
}
