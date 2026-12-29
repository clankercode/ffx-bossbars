// Lane textsafe (ISS-024): the safe-length walk over game-encoded text bytes.
//
// Fahrenheit 1.1.0 FhEncoding.decode (src/core/encoding.cs, decode()) reads
// src[i + 1] for every one-arg and two-byte op without a bounds check, may
// consume three bytes for 0x04, and does byte.CreateChecked(arg - 0x30) for
// the 0x30-based ops (0x07/0x09/0x10/0x12, 0x13..0x22). A span cut at the NUL whose
// last bytes are such an op, or a stale buffer with an arg below 0x30, makes it
// throw IndexOutOfRangeException or OverflowException. decodable_prefix walks
// the same op-length table and returns the longest prefix the decoder can walk
// without either; callers decode only that prefix. Pure code: no Fahrenheit,
// no game memory. Shared with ff33.control (its readouts decode through it too).

namespace Xertrov.BossBars;

public static class TextBytes {
    /// <summary>
    ///     The length of the longest prefix of <paramref name="src"/> that
    ///     FhEncoding.decode can walk without reading past the end or
    ///     underflowing a 0x30-based argument. A 0x00 (end) op is included and
    ///     ends the walk, as it ends the decoder.
    /// </summary>
    public static int decodable_prefix(ReadOnlySpan<byte> src) {
        int n   = src.Length;
        int i   = 0;
        // the safe cut so far: 0x02/0x05 peek at src[i + 1] but step one byte,
        // so a cut right after one of them would leave the decoder reading past
        // the end; cut only after ops that do not peek beyond themselves
        int cut = 0;

        while (i < n) {
            byte op = src[i];
            if (op == 0x00) { return i + 1; }

            int step = op_length(src, i);
            if (step <= 0) { break; }   // the op runs past the end or has a bad arg

            i += step;
            if (op is not (0x02 or 0x05)) { cut = i; }
        }
        return cut;
    }

    /// <summary>
    ///     The length of the usable output a decode that threw left in its zeroed
    ///     destination <paramref name="dest"/>: up to the first NUL, minus a marker
    ///     whose closing brace was never written and a UTF-8 sequence cut short.
    /// </summary>
    public static int partial_output(ReadOnlySpan<byte> dest) {
        int n = dest.IndexOf((byte)0);
        if (n < 0) { n = dest.Length; }

        int open  = dest[..n].LastIndexOf((byte)'{');
        int close = dest[..n].LastIndexOf((byte)'}');
        if (open > close) { n = open; }

        // drop a trailing lead byte whose continuation bytes are missing
        int k = n;
        while (k > 0 && (dest[k - 1] & 0xC0) == 0x80) { k--; }   // back over continuation bytes
        if (k > 0 && dest[k - 1] >= 0xC0) {
            byte lead = dest[k - 1];
            int need = lead >= 0xF0 ? 4 : lead >= 0xE0 ? 3 : 2;
            if (n - (k - 1) < need) { n = k - 1; }
        }
        return n;
    }

    /// <summary>Bytes the op at <paramref name="i"/> consumes, or 0 when the decoder
    /// would throw on it (bytes past the end, or a 0x30-based arg below 0x30).</summary>
    private static int op_length(ReadOnlySpan<byte> src, int i) {
        byte op      = src[i];
        bool has_arg = i + 1 < src.Length;

        switch (op) {
            // 0-arg ops - {BREAK|LF}
            case 0x01 or 0x03:
                return 1;
            // 1-arg ops - {COLOR|BTN|KEY}
            case 0x0A or 0x0B or 0x23:
                return has_arg ? 2 : 0;
            // 0x30-based arg ops - {SPACE|TIME|CHOICE|VAR} and {MACRO} 0x13..0x22
            case 0x07 or 0x09 or 0x10 or 0x12:
            case >= 0x13 and <= 0x22:
                return has_arg && src[i + 1] >= 0x30 ? 2 : 0;
            // CJK expression: 0x04 [page 0x2B..0x2F] index; the decoder indexes its
            // table with (page - 0x2B) * 0xD0 + (index - 0x30), so a page below 0x2B
            // or a three-byte index below 0x30 is no encoding the game writes
            case 0x04: {
                if (!has_arg) { return 0; }
                byte e1 = src[i + 1];
                if (e1 >= 0x30) { return 2; }
                if (e1 < 0x2B || i + 2 >= src.Length) { return 0; }
                return src[i + 2] >= 0x30 ? 3 : 0;
            }
            // two-byte characters
            case >= 0x2C and <= 0x2F:
                return has_arg ? 2 : 0;
            // unknown ops the decoder embeds with the next byte but steps over by one
            case 0x02 or 0x05:
                return has_arg ? 1 : 0;
            // unknown 1-arg ops, embedded literally
            case 0x06 or 0x08 or (>= 0x0C and <= 0x0F) or 0x11 or (>= 0x24 and <= 0x2B):
                return has_arg ? 2 : 0;
            // regular character
            default:
                return 1;
        }
    }
}
