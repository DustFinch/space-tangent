// SPDX-License-Identifier: GPL-2.0-or-later
namespace SpaceTangent.Application;

/// <summary>
/// A requested operation cannot run in the current state, such as a camera mode the
/// loaded world does not provide or a busy or exhausted resource. The interface reports
/// these to the user; other <see cref="InvalidOperationException"/>s are defects.
/// </summary>
public sealed class OperationUnavailableException(string message) : InvalidOperationException(message);
