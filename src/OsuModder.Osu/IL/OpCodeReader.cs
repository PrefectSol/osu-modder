using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;

namespace OsuModder.Osu.IL
{
    public sealed class OpCodeReader
    {
        private static readonly OpCode[] SingleByteOpCodes = new OpCode[256];
        private static readonly OpCode[] MultiByteOpCodes = new OpCode[256];

        private readonly byte[] _il;
        private int _position;

        static OpCodeReader()
        {
            foreach (FieldInfo field in typeof(OpCodes).GetFields(BindingFlags.Public | BindingFlags.Static))
            {
                if (field.FieldType != typeof(OpCode))
                {
                    continue;
                }

                OpCode opCode = (OpCode)field.GetValue(null)!;
                ushort value = unchecked((ushort)opCode.Value);
                if (value < 0x100)
                {
                    SingleByteOpCodes[value] = opCode;
                }
                else if ((value & 0xFF00) == 0xFE00)
                {
                    MultiByteOpCodes[value & 0xFF] = opCode;
                }
            }
        }

        public OpCodeReader(byte[] il)
        {
            _il = il;
            _position = 0;
        }

        public IEnumerable<OpCode> ReadAll()
        {
            while (_position < _il.Length)
            {
                byte code = _il[_position++];
                OpCode opCode;
                if (code == 0xFE)
                {
                    if (_position >= _il.Length)
                    {
                        yield break;
                    }

                    opCode = MultiByteOpCodes[_il[_position++]];
                }
                else
                {
                    opCode = SingleByteOpCodes[code];
                }

                SkipOperand(opCode.OperandType);
                yield return opCode;
            }
        }

        private void SkipOperand(OperandType operandType)
        {
            switch (operandType)
            {
                case OperandType.InlineNone:
                    break;
                case OperandType.ShortInlineBrTarget:
                case OperandType.ShortInlineI:
                case OperandType.ShortInlineVar:
                    _position += 1;
                    break;
                case OperandType.InlineVar:
                    _position += 2;
                    break;
                case OperandType.InlineBrTarget:
                case OperandType.InlineField:
                case OperandType.InlineI:
                case OperandType.InlineMethod:
                case OperandType.InlineSig:
                case OperandType.InlineString:
                case OperandType.InlineTok:
                case OperandType.InlineType:
                case OperandType.ShortInlineR:
                    _position += 4;
                    break;
                case OperandType.InlineI8:
                case OperandType.InlineR:
                    _position += 8;
                    break;
                case OperandType.InlineSwitch:
                    if (_position + 4 > _il.Length)
                    {
                        _position = _il.Length;
                        return;
                    }

                    int count = BitConverter.ToInt32(_il, _position);
                    _position += 4 + (count * 4);
                    break;
            }
        }
    }
}
