// SPDX-License-Identifier: GPL-2.0-or-later
using SpaceTangent.Core.Addons;

namespace SpaceTangent.Application;

/// <summary>Separates failures the user can act on from defects.</summary>
public static class ExpectedFailures
{
    /// <summary>
    /// True for failures of input data, files or an unavailable operation, which the interface reports as a
    /// status message. Exceptions annotated at the add-on read boundary are add-on input errors by the core's
    /// contract. Everything else is a defect and should propagate, so logs and probes see it.
    /// </summary>
    public static bool IsExpected(Exception error) =>
        error is IOException or UnauthorizedAccessException or InvalidDataException or FormatException
            or System.Text.Json.JsonException or ArgumentOutOfRangeException or NotSupportedException
            or OperationUnavailableException
        || AddonDiagnostics.Get(error) is not null;
}
