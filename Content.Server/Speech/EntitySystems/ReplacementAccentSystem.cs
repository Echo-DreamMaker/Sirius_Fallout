using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Content.Server.Speech.Components;
using Content.Shared.Speech;
using JetBrains.Annotations;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server.Speech.EntitySystems
{
    // TODO: Code in-game languages and make this a language
    /// <summary>
    /// Replaces text in messages, either with full replacements or word replacements.
    /// </summary>
    public sealed class ReplacementAccentSystem : EntitySystem
    {
        // #Sirius Perf: один скомпилированный regex на строку-источник вместо 42*2 regex на реплику.
        private static readonly ConcurrentDictionary<string, Regex> ReplacementRegexes = new();

        [Dependency] private readonly IPrototypeManager _proto = default!;
        [Dependency] private readonly IRobustRandom _random = default!;
        [Dependency] private readonly ILocalizationManager _loc = default!;

        public override void Initialize()
        {
            SubscribeLocalEvent<ReplacementAccentComponent, AccentGetEvent>(OnAccent);
        }

        private void OnAccent(EntityUid uid, ReplacementAccentComponent component, AccentGetEvent args)
        {
            if (!_random.Prob(component.ReplacementChance))
                return;

            args.Message = ApplyReplacements(args.Message, component.Accent);
        }

        /// <summary>
        ///     Attempts to apply a given replacement accent prototype to a message.
        /// </summary>
        [PublicAPI]
        public string ApplyReplacements(string message, string accent)
        {
            if (!_proto.TryIndex<ReplacementAccentPrototype>(accent, out var prototype))
                return message;

            // Prioritize fully replacing if that exists--
            // ideally both aren't used at the same time (but we don't have a way to enforce that in serialization yet)
            if (prototype.FullReplacements != null)
            {
                return prototype.FullReplacements.Length != 0 ? Loc.GetString(_random.Pick(prototype.FullReplacements)) : "";
            }

            if (prototype.WordReplacements != null)
            {
                // Prohibition of repeated word replacements.
                // All replaced words placed in the final message are placed here as dashes (___) with the same length.
                // The regex search goes through this buffer message, from which the already replaced words are crossed out,
                // ensuring that the replaced words cannot be replaced again.
                var maskMessage = message;

                foreach (var (first, replace) in prototype.WordReplacements)
                {
                    var f = _loc.GetString(first);
                    // #Sirius Fix: пустой источник давал regex, совпадающий с каждой позицией.
                    if (string.IsNullOrEmpty(f))
                        continue;

                    var r = _loc.GetString(replace);
                    // #Sirius Perf: O(2N) на совпадение (Count + Match) → O(N) с одним скомпилированным regex.
                    // Локализованные строки экранируются: раньше они подставлялись в regex как есть.
                    var regex = ReplacementRegexes.GetOrAdd(f, key =>
                        new Regex($@"(?<!\w){Regex.Escape(key)}(?!\w)",
                            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled));

                    Match match;
                    while ((match = regex.Match(maskMessage)).Success)
                    {
                        var replacement = r;

                        // Intelligently replace capitalization
                        // two cases where we will do so:
                        // - the string is all upper case (just uppercase the replacement too)
                        // - the first letter of the word is capitalized (common, just uppercase the first letter too)
                        // any other cases are not really useful or not viable, since the match & replacement can be different
                        // lengths

                        // second expression here is weird--its specifically for single-word capitalization for I or A
                        // dwarf expands I -> Ah, without that it would transform I -> AH
                        // so that second case will only fully-uppercase if the replacement length is also 1
                        if (!match.Value.Any(char.IsLower) && (match.Length > 1 || replacement.Length == 1))
                        {
                            replacement = replacement.ToUpperInvariant();
                        }
                        else if (match.Length >= 1 && replacement.Length >= 1 && char.IsUpper(match.Value[0]))
                        {
                            replacement = replacement[0].ToString().ToUpper() + replacement[1..];
                        }

                        // In-place replace the match with the transformed capitalization replacement
                        message = message.Remove(match.Index, match.Length).Insert(match.Index, replacement);
                        var mask = new string('_', replacement.Length);
                        maskMessage = maskMessage.Remove(match.Index, match.Length).Insert(match.Index, mask);
                    }
                }
            }

            return prototype.ElongateSibilants ? ElongateSibilants(message) : message;
        }

        private static string ElongateSibilants(string message)
        {
            var result = new StringBuilder(message.Length + 8);
            for (var i = 0; i < message.Length; i++)
            {
                var character = message[i];
                result.Append(character);

                if (!IsSibilant(character)
                    || i > 0 && IsSibilant(message[i - 1])
                    || i < message.Length - 1 && IsSibilant(message[i + 1]))
                {
                    continue;
                }

                result.Append(character);
            }

            return result.ToString();
        }

        private static bool IsSibilant(char character)
        {
            return character is 's' or 'S';
        }
    }
}
