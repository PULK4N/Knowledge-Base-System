using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;

namespace PolicyModule.Domain.Events;

public interface IDefaultToolsPolicyUpdated : IEvent;

public sealed record DefaultToolsPolicyUpdatedV1(string Template) : IDefaultToolsPolicyUpdated
{
    public object Apply(object stateData, EventExecutionInfo eventExecutionInfo)
    {
        var state = (GeneralPoliciesStateData)stateData;
        state.DefaultToolsPolicy = Template;
        return state;
    }
}
