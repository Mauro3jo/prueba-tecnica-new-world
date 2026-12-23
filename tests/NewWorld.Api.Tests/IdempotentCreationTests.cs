using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NewWorld.Api.Data;
using NewWorld.Api.Inspections;
using NewWorld.Api.Models;
using NewWorld.Api.Security;
namespace NewWorld.Api.Tests;
[Collection("Postgres")]
public sealed class IdempotentCreationTests(PostgresFixture postgres)
{
    private static Task<HttpResponseMessage> Post(HttpClient client, Guid key, object? body = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/inspections") { Content = JsonContent.Create(body ?? WorkflowDatabase.ValidCreate()) };
        request.Headers.Add("Idempotency-Key", key.ToString("D")); return client.SendAsync(request);
    }
    [Fact]
    public async Task Retry_after_response_loss_and_resolution_replays_one_creation_but_GET_has_current_state()
    {
        await using var database = await WorkflowDatabase.CreateAsync(postgres.ConnectionString); await using var factory = database.Factory();
        using var inspector = WorkflowDatabase.Client(factory); using var supervisor = WorkflowDatabase.Client(factory); await database.LoginAsync(inspector); await database.LoginAsync(supervisor, true);
        var key = Guid.NewGuid(); using var lost = await Post(inspector, key); Assert.Equal(HttpStatusCode.Created, lost.StatusCode);
        // Pretend the first response was lost to the caller: retry sends the same intent.
        using var retry = await Post(inspector, key); Assert.Equal(HttpStatusCode.Created, retry.StatusCode);
        var created = (await retry.Content.ReadFromJsonAsync<InspectionMutation>())!;
        Assert.Equal((await lost.Content.ReadFromJsonAsync<InspectionMutation>())!.Id, created.Id);
        using var resolved = await supervisor.PostAsJsonAsync($"/api/inspections/{created.Id}/decision", new { version = 1, decision = "approve", reason = "Revisión sintética idempotente." }); Assert.Equal(HttpStatusCode.OK, resolved.StatusCode);
        using var replay = await Post(inspector, key); var ack = (await replay.Content.ReadFromJsonAsync<InspectionMutation>())!;
        Assert.Equal(created, ack);
        var detail = (await inspector.GetFromJsonAsync<InspectionDetail>($"/api/inspections/{created.Id}"))!; Assert.Equal("Approved", detail.State); Assert.Equal(2, detail.Version);
        await using var fresh = database.NewContext(); Assert.Equal(1, await fresh.Inspections.CountAsync()); Assert.Equal(2, await fresh.InspectionEvents.CountAsync()); Assert.Equal(1, await fresh.CreationAttempts.CountAsync());
    }
    [Fact]
    public async Task Two_concurrent_sessions_of_one_actor_with_same_key_produce_one_inspection_and_event()
    {
        await using var database = await WorkflowDatabase.CreateAsync(postgres.ConnectionString); await using var factory = database.Factory();
        using var a = WorkflowDatabase.Client(factory); using var b = WorkflowDatabase.Client(factory); await database.LoginAsync(a); await database.LoginAsync(b);
        var key = Guid.NewGuid(); var responses = await Task.WhenAll(Post(a,key),Post(b,key)).WaitAsync(TimeSpan.FromSeconds(15));
        try
        {
            Assert.All(responses, x => Assert.Equal(HttpStatusCode.Created,x.StatusCode));
            Assert.Equal((await responses[0].Content.ReadFromJsonAsync<InspectionMutation>())!.Id,(await responses[1].Content.ReadFromJsonAsync<InspectionMutation>())!.Id);
            await using var fresh = database.NewContext(); Assert.Equal(1,await fresh.Inspections.CountAsync()); Assert.Equal(1,await fresh.InspectionEvents.CountAsync()); Assert.Equal(1,await fresh.CreationAttempts.CountAsync());
        }
        finally { foreach(var response in responses) response.Dispose(); }
    }
    [Fact]
    public async Task Different_payload_same_key_is_409_but_distinct_attempt_same_VIN_is_legitimate()
    {
        await using var database = await WorkflowDatabase.CreateAsync(postgres.ConnectionString); await using var factory = database.Factory(); using var client = WorkflowDatabase.Client(factory); await database.LoginAsync(client);
        var key=Guid.NewGuid(); using var first=await Post(client,key); Assert.Equal(HttpStatusCode.Created,first.StatusCode);
        using var conflict=await Post(client,key,new { vin="1HGZZZAA8TZ000001",observations="Otro cotejo",differences="Sin diferencias declaradas." });
        Assert.Equal(HttpStatusCode.Conflict,conflict.StatusCode); Assert.Equal("application/problem+json",conflict.Content.Headers.ContentType?.MediaType);
        using var another=await Post(client,Guid.NewGuid()); Assert.Equal(HttpStatusCode.Created,another.StatusCode);
        Assert.NotEqual((await first.Content.ReadFromJsonAsync<InspectionMutation>())!.Id,(await another.Content.ReadFromJsonAsync<InspectionMutation>())!.Id);
        await using var fresh=database.NewContext(); Assert.Equal(2,await fresh.Inspections.CountAsync()); Assert.Equal(2,await fresh.InspectionEvents.CountAsync());
    }
    [Fact]
    public async Task Key_is_scoped_to_authenticated_identity_not_shared_between_inspectors()
    {
        await using var database=await WorkflowDatabase.CreateAsync(postgres.ConnectionString); await using var factory=database.Factory(); using var a=WorkflowDatabase.Client(factory); using var b=WorkflowDatabase.Client(factory); await database.LoginAsync(a);
        var email="inspector-"+Guid.NewGuid().ToString("N")+"@demo.invalid"; var password=Convert.ToHexString(RandomNumberGenerator.GetBytes(24))+"aA1!";
        await using(var scope=factory.Services.CreateAsyncScope())
        {
            var manager=scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();var user=new AppUser {Email=email,UserName=email,EmailConfirmed=true};
            Assert.True((await manager.CreateAsync(user,password)).Succeeded);Assert.True((await manager.AddToRoleAsync(user,SecuritySetup.Inspector)).Succeeded);
        }
        await database.LoginAsync(b,email:email,password:password); var key=Guid.NewGuid();using var first=await Post(a,key);using var second=await Post(b,key);
        Assert.Equal(HttpStatusCode.Created,first.StatusCode);Assert.Equal(HttpStatusCode.Created,second.StatusCode);
        Assert.NotEqual((await first.Content.ReadFromJsonAsync<InspectionMutation>())!.Id,(await second.Content.ReadFromJsonAsync<InspectionMutation>())!.Id);
        await using var fresh=database.NewContext();Assert.Equal(2,await fresh.CreationAttempts.Select(x=>x.ActorId).Distinct().CountAsync());
    }
    [Fact]
    public async Task Failed_history_rolls_back_attempt_so_same_intent_can_be_retried_and_invalid_key_has_field_error()
    {
        var failure=new FailEventWrite(EventKind.Created){Enabled=true};await using var database=await WorkflowDatabase.CreateAsync(postgres.ConnectionString);await using var factory=database.Factory(failure);using var client=WorkflowDatabase.Client(factory);await database.LoginAsync(client);
        var key=Guid.NewGuid();using var failed=await Post(client,key);Assert.Equal(HttpStatusCode.InternalServerError,failed.StatusCode);
        await using(var fresh=database.NewContext()){Assert.Equal(0,await fresh.Inspections.CountAsync());Assert.Equal(0,await fresh.InspectionEvents.CountAsync());Assert.Equal(0,await fresh.CreationAttempts.CountAsync());}
        failure.Enabled=false;using var retry=await Post(client,key);Assert.Equal(HttpStatusCode.Created,retry.StatusCode);
        using var invalid=await Post(client,Guid.Empty);Assert.Equal(HttpStatusCode.BadRequest,invalid.StatusCode);
        Assert.True((await invalid.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>()).GetProperty("errors").TryGetProperty("idempotencyKey",out _));
    }
}
