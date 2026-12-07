using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace StikerinApi.Helpers;

/// <summary>
/// Flattens model validation errors into a simple list of messages.
/// </summary>
public static class ModelStateHelper
{
    public static IReadOnlyList<string> GetErrors(ModelStateDictionary modelState)
    {
        List<string> errors = new List<string>();

        foreach (ModelStateEntry entry in modelState.Values)
        {
            foreach (ModelError error in entry.Errors)
            {
                errors.Add(error.ErrorMessage);
            }
        }

        return errors;
    }
}
