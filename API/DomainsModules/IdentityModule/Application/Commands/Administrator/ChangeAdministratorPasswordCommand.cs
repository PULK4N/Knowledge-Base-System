using ActionModule.Shared;
using ActionModule.Shared.Models;
using EventSourcing.Core;
using EventSourcing.Shared.Models;
using IdentityModule.Domain;
using IdentityModule.Domain.Events;
using Microsoft.AspNetCore.Identity;
using StateMachineIds = SharedModule.Constants.StateMachineIds;

namespace IdentityModule.Application.Commands;

/// <summary>
/// Sets the administrator's password. The first change replaces the initial password of the seeded
/// administrator.
/// </summary>
public sealed class ChangeAdministratorPasswordCommand(
    StateMachineHandler handler,
    IPasswordHasher<AccountStateData> hasher)
    : Command<bool>
{
    public string CurrentPassword { get; set; } = string.Empty;
    public string NewPassword { get; set; } = string.Empty;
    public string ConfirmPassword { get; set; } = string.Empty;

    private AccountStateData? _administrator;

    public override async Task<bool> CanExecute(Executor executor)
    {
        _administrator = (await handler.GetByAggregateId(IdentityDefaults.AdministratorId))?.StateData
            as AccountStateData;
        return _administrator is not null
               && IdentityDefaults.PasswordMatches(hasher, _administrator, CurrentPassword)
               && IdentityDefaults.IsValidNewPassword(NewPassword, ConfirmPassword);
    }

    protected override async Task<bool> ExecuteInternal(Executor executor)
    {
        await handler.ExecuteEvents(EventPayload.Create(executor.Id, IdentityDefaults.AdministratorId,
            StateMachineIds.Identity,
            new AdministratorPasswordChangedV1(hasher.HashPassword(_administrator!, NewPassword))));
        return true;
    }
}
