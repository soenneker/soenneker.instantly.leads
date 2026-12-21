using Microsoft.Extensions.Logging;
using System;
using Soenneker.Instantly.Leads.Abstract;
using System.Threading.Tasks;
using System.Threading;
using Microsoft.Extensions.Configuration;
using Soenneker.Extensions.String;
using System.Collections.Generic;
using Soenneker.Extensions.ValueTask;
using Soenneker.Instantly.ClientUtil.Abstract;
using Soenneker.Instantly.OpenApiClient;
using Soenneker.Instantly.OpenApiClient.Api.V2.Leads;
using Soenneker.Instantly.OpenApiClient.Models;
using Soenneker.Extensions.Task;

namespace Soenneker.Instantly.Leads;

/// <inheritdoc cref="IInstantlyLeadUtil" />
public sealed class InstantlyLeadUtil : IInstantlyLeadUtil
{
    private static readonly Action<ILogger, string?, string?, Exception?> _logAdd =
        LoggerMessage.Define<string?, string?>(LogLevel.Debug, default, "Adding lead ({email}) to Instantly campaign ({CampaignId})...", new LogDefineOptions { SkipEnabledCheck = true });

    private static readonly Action<ILogger, string?, string?, Exception?> _logGetByEmail =
        LoggerMessage.Define<string?, string?>(LogLevel.Debug, default, "Getting lead from Instantly with email ({email}) and campaign ({CampaignId})...", new LogDefineOptions { SkipEnabledCheck = true });

    private static readonly Action<ILogger, string?, string?, Exception?> _logSearch =
        LoggerMessage.Define<string?, string?>(LogLevel.Debug, default, "Searching for lead from Instantly with email ({email}) and campaign ({CampaignId})...", new LogDefineOptions { SkipEnabledCheck = true });

    private static readonly Action<ILogger, string?, string?, Exception?> _logDelete =
        LoggerMessage.Define<string?, string?>(LogLevel.Warning, default, "Deleting leads from Instantly with emails ({emails}) and campaign ({CampaignId})...", new LogDefineOptions { SkipEnabledCheck = true });

    private readonly IInstantlyOpenApiClientUtil _instantlyClient;
    private readonly ILogger<InstantlyLeadUtil> _logger;

    private readonly bool _log;

    public InstantlyLeadUtil(IInstantlyOpenApiClientUtil instantlyClient, ILogger<InstantlyLeadUtil> logger, IConfiguration config)
    {
        _instantlyClient = instantlyClient;
        _logger = logger;

        _log = config.GetValue<bool>("Instantly:LogEnabled");
    }

    public async ValueTask<Lead?> Add(CreateLeadRequest lead, string campaignId, CancellationToken cancellationToken = default)
    {
        lead.Campaign = campaignId;
        lead.Email = lead.Email?.ToLowerInvariantFast();

        if (_log && _logger.IsEnabled(LogLevel.Debug))
            _logAdd(_logger, lead.Email, campaignId, null);

        InstantlyOpenApiClient client = await _instantlyClient.Get(cancellationToken).NoSync();

        return await client.Api.V2.Leads.PostAsync(lead, null, cancellationToken).NoSync();
    }

    public async ValueTask<Lead?> Add(CreateLeadRequest request, CancellationToken cancellationToken = default)
    {
        request.Email = request.Email?.ToLowerInvariantFast();

        if (_log && _logger.IsEnabled(LogLevel.Debug))
            _logAdd(_logger, request.Email, request.Campaign, null);

        InstantlyOpenApiClient client = await _instantlyClient.Get(cancellationToken).NoSync();

        return await client.Api.V2.Leads.PostAsync(request, null, cancellationToken).NoSync();
    }

    public async ValueTask<Lead?> GetByEmail(string email, string? campaignId = null, CancellationToken cancellationToken = default)
    {
        email = email.ToLowerInvariantFast();

        if (_log && _logger.IsEnabled(LogLevel.Debug))
            _logGetByEmail(_logger, email, campaignId, null);

        InstantlyOpenApiClient client = await _instantlyClient.Get(cancellationToken).NoSync();

        var requestBody = new ListLeadsRequest
        {
            Contacts = [email],
            Limit = 1
        };

        if (campaignId != null)
            requestBody.Campaign = campaignId;

        ListLeads200Response? response = await client.Api.V2.Leads.List.PostAsync(requestBody, null, cancellationToken).NoSync();

        return response?.Items is { Count: > 0 } items ? items[0] : null;
    }

    public async ValueTask<List<Lead>?> Search(string email, string? campaignId = null, CancellationToken cancellationToken = default)
    {
        email = email.ToLowerInvariantFast();

        if (_log && _logger.IsEnabled(LogLevel.Debug))
            _logSearch(_logger, email, campaignId, null);

        InstantlyOpenApiClient client = await _instantlyClient.Get(cancellationToken).NoSync();

        var requestBody = new ListLeadsRequest
        {
            Contacts = [email]
        };

        if (campaignId != null)
            requestBody.Campaign = campaignId;

        ListLeads200Response? response = await client.Api.V2.Leads.List.PostAsync(requestBody, null, cancellationToken).NoSync();

        return response?.Items;
    }

    public async ValueTask<Lead?> Delete(List<string> emails, string? campaignId = null, CancellationToken cancellationToken = default)
    {
        if (_log && _logger.IsEnabled(LogLevel.Warning))
            _logDelete(_logger, string.Join(", ", emails), campaignId, null);

        InstantlyOpenApiClient client = await _instantlyClient.Get(cancellationToken).NoSync();

        var leads = client.Api.V2.Leads;
        var requestBody = new ListLeadsRequest
        {
            Contacts = emails
        };

        if (campaignId != null)
            requestBody.Campaign = campaignId;

        ListLeads200Response? response = await leads.List.PostAsync(requestBody, null, cancellationToken).NoSync();

        if (response?.Items is not { Count: > 0 })
            return null;

        foreach (Lead lead in response.Items)
        {
            if (lead.Id == null)
                continue;

            await leads[lead.Id].DeleteAsync(null, cancellationToken).NoSync();
        }

        return response.Items[0];
    }
}
