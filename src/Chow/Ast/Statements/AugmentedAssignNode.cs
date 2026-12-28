using Chow.Code;

namespace Chow.Syntax
{
    /// <summary>An assignment that applies an operator first, such as <c>x += 1</c>.</summary>
    sealed class AugmentedAssignNode : Node
    {
        /// <summary>
        /// What is read and then assigned: a <see cref="NameNode"/>, an
        /// <see cref="AttributeAccessNode"/> or a <see cref="SubscriptNode"/>.
        /// </summary>
        public Node Target { get; }

        /// <summary>The operator without its <c>=</c>.</summary>
        public Operator Operator { get; }

        public Node Expression { get; }

        public AugmentedAssignNode(Node target, Operator op, Node expr, int line) : base(line)
        {
            Target = target;
            Operator = op;
            Expression = expr;
        }
    }
}
