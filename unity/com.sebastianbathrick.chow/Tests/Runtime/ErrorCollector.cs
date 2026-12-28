using System;
using System.Collections.Generic;
using Chow.Interpreter.Exceptions;

namespace Chow.Unity.Tests
{
    /// <summary>A component that keeps the errors its Chow class raises instead of logging them.</summary>
    class ErrorCollector : ChowMonoBehaviour
    {
        [NonSerialized] public List<ChowException> Errors = new List<ChowException>();
        [NonSerialized] public List<string> EventNames = new List<string>();

        protected override void OnScriptError(ChowException error, string eventName)
        {
            Errors.Add(error);
            EventNames.Add(eventName);
        }
    }
}
