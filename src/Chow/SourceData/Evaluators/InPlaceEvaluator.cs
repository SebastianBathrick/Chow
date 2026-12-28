using System.Runtime.CompilerServices;
using Chow.Code;
using Chow.Interpreter.Exceptions;
using Chow.Interpreter.VM;

namespace Chow.SourceData
{
    /// <summary>
    /// Static service class for <see cref="Processor"/> that evaluates the operator of an augmented
    /// assignment, such as <c>+=</c>. A list, set or dict is changed itself where Python changes it,
    /// so other references to it see the change. Everything else gives a new value, as
    /// <c>x = x + y</c> does.
    /// </summary>
    static class InPlaceEvaluator
    {
        /// <returns>The value to assign: <paramref name="l"/> itself if it was changed.</returns>
        public static SourceValue Evaluate(Operator op, ref SourceValue r, ref SourceValue l)
        {
            // Two ints support every operator here, so there is no error to reword.
            if (l.DataType == DataType.Long && r.DataType == DataType.Long)
            {
                return EvaluateBinary(op, r, l);
            }

            switch (l.DataType)
            {
                case DataType.List:
                case DataType.Set:
                case DataType.Dict:
                    if (TryChange(op, ref r, ref l))
                    {
                        return l;
                    }

                    break;
            }

            return EvaluateWithInPlaceError(op, r, l);
        }

        static bool TryChange(Operator op, ref SourceValue r, ref SourceValue l)
        {
            switch (l.DataType)
            {
                case DataType.List when op == Operator.Add:
                    ((SourceList)l.ToObject()).ExtendWith(r);
                    return true;

                case DataType.List when op == Operator.Multiply && IsInt(ref r):
                    ArithmeticEvaluator.RepeatListInPlace(ref r, ref l);
                    return true;

                case DataType.Dict when op == Operator.BinaryOr:
                    ((SourceDict)l.ToObject()).UpdateWith(r);
                    return true;

                // (CPython: set_ior and the others) Only for another set. `s |= d.keys()` is left to
                // the operator of the keys view, which makes a new set.
                case DataType.Set when SourceSet.IsAnySet(r):
                    return ((SourceSet)l.ToObject()).TryApplyInPlace(op, r);

                default:
                    return false;
            }
        }

        static bool IsInt(ref SourceValue value)
        {
            return value.DataType == DataType.Long
                || value.DataType == DataType.Bool
                || value.DataType == DataType.BigInt;
        }

        // Out of line because a method with a try block keeps none of its locals in registers.
        [MethodImpl(MethodImplOptions.NoInlining)]
        static SourceValue EvaluateWithInPlaceError(Operator op, SourceValue r, SourceValue l)
        {
            try
            {
                return EvaluateBinary(op, r, l);
            }
            catch (DataTypeException error)
            {
                if (error.TryNameInPlaceOperator(out var inPlaceError))
                {
                    throw inPlaceError;
                }

                throw;
            }
        }

        static SourceValue EvaluateBinary(Operator op, SourceValue r, SourceValue l)
        {
            switch (op)
            {
                case Operator.Add:
                    return SourceValue.Add(r, l);
                case Operator.Subtract:
                    return SourceValue.Subtract(r, l);
                case Operator.Multiply:
                    return SourceValue.Multiply(r, l);
                case Operator.Divide:
                    return SourceValue.Divide(r, l);
                case Operator.FloorDivide:
                    return SourceValue.Floor(r, l);
                case Operator.Modulus:
                    return SourceValue.Mod(r, l);
                case Operator.Exponentiate:
                    return SourceValue.Pow(r, l);
                case Operator.BinaryOr:
                    return SourceValue.BitwiseOr(r, l);
                case Operator.BinaryAnd:
                    return SourceValue.BitwiseAnd(r, l);
                case Operator.BinaryXor:
                    return SourceValue.BitwiseXor(r, l);
                default:
                    throw new UnreachableException(nameof(EvaluateBinary));
            }
        }
    }
}
