namespace HtnGraph.Domain
{
    using System;

    /// <summary>One finding of a validation, pointing at one element by kind and ID.</summary>
    public sealed class ValidationIssue
    {
        /// <summary>Creates an issue.</summary>
        /// <param name="severity">Severity.</param>
        /// <param name="code">Stable rule code.</param>
        /// <param name="elementKind">Kind of the element.</param>
        /// <param name="elementId">ID of the element (for a constraint or effect set, its name).</param>
        /// <param name="message">Human-readable explanation.</param>
        /// <exception cref="ArgumentException">code, elementId or message is blank.</exception>
        public ValidationIssue(
            ValidationSeverity severity, string code, ValidationElementKind elementKind, string elementId, string message)
        {
            Severity = severity;
            Code = Require(code, nameof(code));
            ElementKind = elementKind;
            ElementId = Require(elementId, nameof(elementId));
            Message = Require(message, nameof(message));
        }

        /// <summary>Severity.</summary>
        public ValidationSeverity Severity { get; }

        /// <summary>Stable rule code (ValidationCodes or a rule's own).</summary>
        public string Code { get; }

        /// <summary>Kind of the element.</summary>
        public ValidationElementKind ElementKind { get; }

        /// <summary>ID of the element (for a constraint or effect set, its name).</summary>
        public string ElementId { get; }

        /// <summary>Human-readable explanation.</summary>
        public string Message { get; }

        /// <summary>"Warning [method-id-prefix-mismatch] Method attack.fire: message".</summary>
        /// <returns>The text.</returns>
        public override string ToString()
        {
            return Severity + " [" + Code + "] " + ElementKind + " " + ElementId + ": " + Message;
        }

        private static string Require(string text, string parameterName)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                throw new ArgumentException("Value must not be blank", parameterName);
            }

            return text;
        }
    }
}
