using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Text.RegularExpressions;

namespace Agent
{
    internal class Text
    {
        private static string kitu =
            @"[a-zA-Z0-9._%+-]+@[a-zA-Z0-9.-]+\.[a-zA-Z]{2,}" +   // email
            @"|https?://[^\s]+" +                                // URL http/https
            @"|www\.[^\s]+" +                                    // URL www.
            @"|#\w+" +                                           // hashtag
            @"|@\w+" +                                           // mention
            @"|\b(?:\p{L}\.){2,}" +                              // viết tắt có dấu chấm
            @"|\p{L}+(?:[-’']\p{L}+)*" +                         // từ
            @"|\p{N}+(?:[.,:/]\p{N}+)*" +                        // số
            @"|[:;=8xX][-~]?[)(DPpOo/*]+" +                      // emoticon
            @"|<3" +                                             // trái tim
            @"|[\u263a-\u2764]" +                                // emoji phổ biến
            @"|\p{So}";                                          // mọi biểu tượng khác


        //dem tu
        public static int CountWords(string text)
        {
            if (text == null) return 0;
            else
            {
                MatchCollection matches = Regex.Matches(text, kitu);
                return matches.Count;
            }
        }

        //tan suat
        public static Dictionary<string, int> CountWordFrequency(string text)
        {
            var freq = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

            if (text == null) return freq;

            MatchCollection matches = Regex.Matches(text, kitu);
            foreach (Match m in matches)
            {
                string word = m.Value;
                if (freq.ContainsKey(word))
                    freq[word]++;
                else freq[word] = 1;
            }
            return freq;
        }

        //lay tu xuat hien nhieu nhat
        public static KeyValuePair<string, int> GetMost(string text)
        {
            var freq = CountWordFrequency(text);
            if (freq.Count == 0)
                return new KeyValuePair<string, int>("", 0);
            else
                return freq.OrderByDescending(kv => kv.Value).First();
        }
    }
}
