using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace Thisaislan.AutoFieldInjectorEditor.Utilities
{
    /// <summary>
    /// Pure string and code-generation helpers that build field declarations and edit the text of
    /// a script file. Kept free of Editor and UnityEngine state so it can be unit-tested in isolation.
    /// </summary>
    internal static class ScriptGenerator
    {
        /// <summary>The single newline character used in generated code.</summary>
        private const string NewLine = "\n";

        /// <summary>The tab character.</summary>
        private const string Tab = "\t";

        /// <summary>The prefix of a using directive.</summary>
        private const string UsingPrefix = "using ";

        /// <summary>The trailing semicolon of a declaration.</summary>
        private const string Semicolon = ";";

        /// <summary>The default indentation used when no existing indentation can be detected.</summary>
        internal const string DefaultIndent = "    ";

        /// <summary>The namespace required by generic collection types such as List.</summary>
        internal const string GenericCollectionsNamespace = "System.Collections.Generic";

        /// <summary>The pattern used to find existing using directives.</summary>
        internal const string UsingPattern = @"using\s+([\w\.]+)\s*;";

        /// <summary>The pattern used to detect the indentation at the start of a line.</summary>
        private const string IndentationRegexPattern = @"^\s+";

        /// <summary>The pattern used to extract every identifier-like word from the class body.</summary>
        private const string WordPattern = @"\w+";

        /// <summary>Regex that finds all using directives in a script.</summary>
        private static readonly Regex UsingRegex = new Regex(UsingPattern, RegexOptions.Compiled);

        /// <summary>Regex that finds the last using directive in a script.</summary>
        private static readonly Regex UsingRightToLeftRegex = new Regex(UsingPattern, RegexOptions.Compiled | RegexOptions.RightToLeft);

        /// <summary>Regex that captures the leading whitespace of a line.</summary>
        private static readonly Regex IndentationRegex = new Regex(IndentationRegexPattern, RegexOptions.Compiled);

        /// <summary>Regex that extracts every identifier-like word from the class body.</summary>
        private static readonly Regex WordRegex = new Regex(WordPattern, RegexOptions.Compiled);

        /// <summary>The namespaces assumed to already be imported by every Unity script.</summary>
        private static readonly HashSet<string> CommonNamespaceSet = new HashSet<string>
        {
            "System",
            "UnityEngine",
            "System.Collections",
            "System.Collections.Generic"
        };

        /// <summary>
        /// Returns the namespaces of the given types that are not already imported by the script and
        /// are not among the most common Unity namespaces, optionally forcing the generic collection
        /// namespace so generated List fields compile.
        /// </summary>
        /// <param name="scriptContent">The current content of the script.</param>
        /// <param name="fieldTypes">The types the script will reference.</param>
        /// <param name="requireGenericCollections">Whether the generic collection namespace is mandatory.</param>
        /// <returns>The namespaces that still need a using directive.</returns>
        internal static List<string> GetMissingNamespaces(string scriptContent, List<Type> fieldTypes, bool requireGenericCollections)
        {
            HashSet<string> existingUsings = GetExistingUsings(scriptContent);
            HashSet<string> neededNamespaces = GetNeededNamespaces(fieldTypes);

            if (requireGenericCollections)
            {
                neededNamespaces.Add(GenericCollectionsNamespace);
            }

            List<string> missing = new List<string>();
            foreach (string ns in neededNamespaces)
            {
                if (!existingUsings.Contains(ns))
                {
                    missing.Add(ns);
                }
            }

            return missing;
        }

        /// <summary>
        /// Collects the namespaces already imported by the script.
        /// </summary>
        /// <param name="scriptContent">The current content of the script.</param>
        /// <returns>The set of namespaces that already have a using directive.</returns>
        private static HashSet<string> GetExistingUsings(string scriptContent)
        {
            HashSet<string> existingUsings = new HashSet<string>();
            MatchCollection usingMatches = UsingRegex.Matches(scriptContent);

            for (int i = 0; i < usingMatches.Count; i++)
            {
                Match match = usingMatches[i];
                if (match.Groups.Count > 1)
                {
                    existingUsings.Add(match.Groups[1].Value);
                }
            }

            return existingUsings;
        }

        /// <summary>
        /// Collects the namespaces of the given types, ignoring the most common Unity namespaces.
        /// </summary>
        /// <param name="fieldTypes">The types the script will reference.</param>
        /// <returns>The set of namespaces referenced by the types.</returns>
        private static HashSet<string> GetNeededNamespaces(List<Type> fieldTypes)
        {
            HashSet<string> neededNamespaces = new HashSet<string>();

            for (int i = 0; i < fieldTypes.Count; i++)
            {
                Type type = fieldTypes[i];
                string ns = type.Namespace;

                if (string.IsNullOrEmpty(ns) || CommonNamespaceSet.Contains(ns))
                {
                    continue;
                }
                neededNamespaces.Add(ns);
            }
            return neededNamespaces;
        }

        /// <summary>
        /// Inserts using directives for the given namespaces right after the last existing using
        /// directive, or at the start of the file when there is none.
        /// </summary>
        /// <param name="scriptContent">The current content of the script.</param>
        /// <param name="namespaces">The namespaces to import.</param>
        /// <returns>The script content with the new using directives inserted.</returns>
        internal static string InsertUsingDirectives(string scriptContent, List<string> namespaces)
        {
            int insertIndex = FindUsingInsertIndex(scriptContent);
            string usingLines = BuildUsingLines(namespaces);
            return scriptContent.Insert(insertIndex, usingLines + NewLine);
        }

        /// <summary>
        /// Finds the index right after the last using directive, skipping any trailing whitespace.
        /// </summary>
        /// <param name="scriptContent">The current content of the script.</param>
        /// <returns>The index where new using directives should be inserted.</returns>
        private static int FindUsingInsertIndex(string scriptContent)
        {
            Match lastUsing = UsingRightToLeftRegex.Match(scriptContent);

            if (!lastUsing.Success)
            {
                return 0;
            }

            int insertIndex = lastUsing.Index + lastUsing.Length;
            
            while (insertIndex < scriptContent.Length && char.IsWhiteSpace(scriptContent[insertIndex]))
            {
                insertIndex++;
            }
            return insertIndex;
        }

        /// <summary>
        /// Builds the text of the using directives for the given namespaces.
        /// </summary>
        /// <param name="namespaces">The namespaces to import.</param>
        /// <returns>The concatenated using directive lines.</returns>
        private static string BuildUsingLines(List<string> namespaces)
        {
            StringBuilder builder = new StringBuilder();

            for (int i = 0; i < namespaces.Count; i++)
            {
                builder.Append(UsingPrefix).Append(namespaces[i]).Append(Semicolon).Append(NewLine);
            }

            return builder.ToString();
        }

        /// <summary>
        /// Determines the indentation to use for new fields, reusing the indentation of the first
        /// class member or deriving it from the class declaration.
        /// </summary>
        /// <param name="script">The current content of the script.</param>
        /// <param name="className">The name of the class to insert the fields into.</param>
        /// <returns>The indentation string for new fields.</returns>
        internal static string GetFieldIndent(string script, string className)
        {
            Match classMatch = FindClass(script, className);

            if (!classMatch.Success)
            {
                return DefaultIndent;
            }

            // Only inspect the first class-body line. A whole-file regex can mistake locals inside
            // methods or property accessors for fields and return an indentation that nests the
            // generated field inside a get/set block.
            string firstMemberIndent = FindFirstMemberIndent(script, classMatch);
            if (firstMemberIndent != null)
            {
                return firstMemberIndent;
            }

            string classIndent = DetectIndentation(script, className);
            return BuildIndentFromClassIndent(classIndent);
        }

        /// <summary>
        /// Reads the indentation from the first non-empty line in the class body. It deliberately
        /// does not search deeper into the class, where method and property contents are nested.
        /// </summary>
        private static string FindFirstMemberIndent(string script, Match classMatch)
        {
            int openingBrace = classMatch.Index + classMatch.Length - 1;
            int lineStart = script.IndexOf('\n', openingBrace);

            if (lineStart < 0)
            {
                lineStart = script.IndexOf('\r', openingBrace);
                if (lineStart < 0)
                {
                    return null;
                }
            }

            // If the class already has content on the opening-brace line, do not accidentally
            // infer indentation from a later class or namespace elsewhere in the file.
            for (int i = openingBrace + 1; i < lineStart; i++)
            {
                if (!char.IsWhiteSpace(script[i]))
                {
                    return null;
                }
            }

            int cursor = lineStart + 1;
            if (script[lineStart] == '\r' && cursor < script.Length && script[cursor] == '\n')
            {
                cursor++;
            }

            while (cursor < script.Length)
            {
                int lineEnd = cursor;
                while (lineEnd < script.Length && script[lineEnd] != '\r' && script[lineEnd] != '\n')
                {
                    lineEnd++;
                }

                string line = script.Substring(cursor, lineEnd - cursor);
                Match indentationMatch = IndentationRegex.Match(line);
                string content = line.Substring(indentationMatch.Length).Trim();

                if (content.Length > 0)
                {
                    if (content == "}" || content.StartsWith("#", StringComparison.Ordinal))
                    {
                        if (content == "}")
                        {
                            return null;
                        }
                    }
                    else
                    {
                        return indentationMatch.Value;
                    }
                }

                if (lineEnd >= script.Length)
                {
                    break;
                }

                cursor = lineEnd + 1;
                if (script[lineEnd] == '\r' && cursor < script.Length && script[cursor] == '\n')
                {
                    cursor++;
                }
            }

            return null;
        }

        /// <summary>
        /// Builds the field indentation from the indentation of the class declaration, matching its
        /// use of tabs or spaces.
        /// </summary>
        /// <param name="classIndent">The indentation of the class declaration, or null.</param>
        /// <returns>The indentation for new fields.</returns>
        private static string BuildIndentFromClassIndent(string classIndent)
        {
            if (string.IsNullOrEmpty(classIndent))
            {
                classIndent = string.Empty;
            }

            if (classIndent.Contains(Tab))
            {
                return classIndent + Tab;
            }

            return classIndent + DefaultIndent;
        }

        /// <summary>
        /// Inserts the given field declarations at the beginning of the class body. Placing generated
        /// fields before all existing members is deterministic and cannot accidentally insert them
        /// inside a method or property accessor.
        /// </summary>
        /// <param name="script">The current content of the script.</param>
        /// <param name="className">The name of the class to insert the fields into.</param>
        /// <param name="fieldDeclarations">The field declaration texts to insert.</param>
        /// <returns>The script content with the fields inserted.</returns>
        internal static string InsertFields(string script, string className, List<string> fieldDeclarations)
        {
            if (fieldDeclarations == null || fieldDeclarations.Count == 0)
            {
                return script;
            }

            Match classMatch = FindClass(script, className);

            if (!classMatch.Success)
            {
                return script;
            }

            bool needsLeadingNewLine;
            int insertIndex = FindInsertionIndex(script, classMatch, out needsLeadingNewLine);
            string newLine = DetectNewLine(script);
            string insertText = BuildInsertText(fieldDeclarations, newLine, needsLeadingNewLine);

            return script.Insert(insertIndex, insertText);
        }

        /// <summary>
        /// Returns an insertion point immediately inside the class body, before its first member.
        /// This intentionally avoids scanning for field-looking text throughout methods and
        /// property accessors, where a regex can mistake local statements for class members.
        /// </summary>
        private static int FindInsertionIndex(string script, Match classMatch, out bool needsLeadingNewLine)
        {
            int openingBrace = classMatch.Index + classMatch.Length - 1;
            int cursor = openingBrace + 1;

            // For the usual multi-line class declaration, consume the line break after the opening
            // brace so the generated first field begins on the next line without an extra blank line.
            while (cursor < script.Length && (script[cursor] == ' ' || script[cursor] == '\t'))
            {
                cursor++;
            }

            if (cursor < script.Length && script[cursor] == '\r')
            {
                cursor++;
                if (cursor < script.Length && script[cursor] == '\n')
                {
                    cursor++;
                }

                needsLeadingNewLine = false;
                return cursor;
            }

            if (cursor < script.Length && script[cursor] == '\n')
            {
                needsLeadingNewLine = false;
                return cursor + 1;
            }

            // A one-line class still gets a line break before the generated member.
            needsLeadingNewLine = true;
            return openingBrace + 1;
        }

        /// <summary>
        /// Builds the inserted text using the source file's newline convention. The generated fields
        /// are placed at class scope and separated from existing members by one blank line.
        /// </summary>
        private static string BuildInsertText(List<string> fieldDeclarations, string newLine, bool needsLeadingNewLine)
        {
            StringBuilder builder = new StringBuilder();

            if (needsLeadingNewLine)
            {
                builder.Append(newLine);
            }

            for (int i = 0; i < fieldDeclarations.Count; i++)
            {
                if (i > 0)
                {
                    builder.Append(newLine).Append(newLine);
                }

                builder.Append(NormalizeNewLines(fieldDeclarations[i], newLine));
            }

            builder.Append(newLine).Append(newLine);
            return builder.ToString();
        }

        /// <summary>Converts line breaks in a generated declaration to the source file's convention.</summary>
        private static string NormalizeNewLines(string value, string newLine)
        {
            return value.Replace("\r\n", "\n").Replace("\r", "\n").Replace("\n", newLine);
        }

        /// <summary>Detects CRLF or LF line endings, defaulting to LF when the file has no line breaks.</summary>
        private static string DetectNewLine(string script)
        {
            int lineFeedIndex = script.IndexOf('\n');
            if (lineFeedIndex >= 0 && lineFeedIndex > 0 && script[lineFeedIndex - 1] == '\r')
            {
                return "\r\n";
            }

            int carriageReturnIndex = script.IndexOf('\r');
            if (carriageReturnIndex >= 0 && (lineFeedIndex < 0 || carriageReturnIndex < lineFeedIndex))
            {
                return "\r";
            }

            return NewLine;
        }

        /// <summary>
        /// Returns every identifier mentioned in the class body together with the class name itself.
        /// Members are matched by word boundary so this also covers fields, properties, methods and
        /// local variables.
        /// </summary>
        /// <param name="script">The current content of the script.</param>
        /// <param name="className">The name of the class to inspect.</param>
        /// <returns>The set of member names declared in the class body.</returns>
        internal static HashSet<string> GetMemberNames(string script, string className)
        {
            HashSet<string> memberNames = new HashSet<string>
            {
                className
            };

            Match classMatch = FindClass(script, className);

            if (!classMatch.Success)
            {
                return memberNames;
            }

            string classBody = ExtractClassBody(script, classMatch);

            if (classBody == null)
            {
                return memberNames;
            }

            MatchCollection wordMatches = WordRegex.Matches(classBody);

            for (int i = 0; i < wordMatches.Count; i++)
            {
                memberNames.Add(wordMatches[i].Value);
            }
            return memberNames;
        }

        /// <summary>
        /// Extracts the text between the class braces by brace-matching.
        /// </summary>
        /// <param name="script">The current content of the script.</param>
        /// <param name="classMatch">The match of the class declaration.</param>
        /// <returns>The class body text, or null when the braces are unbalanced.</returns>
        private static string ExtractClassBody(string script, Match classMatch)
        {
            int openBrace = classMatch.Index + classMatch.Length - 1;
            int depth = 0;

            for (int i = openBrace; i < script.Length; i++)
            {
                char c = script[i];
                if (c == '{')
                {
                    depth++;
                }
                else if (c == '}')
                {
                    depth--;
                    if (depth == 0)
                    {
                        return script.Substring(openBrace + 1, i - openBrace - 1);
                    }
                }
            }
            return null;
        }

        /// <summary>
        /// Finds the class declaration with the given name in the script.
        /// </summary>
        /// <param name="script">The current content of the script.</param>
        /// <param name="className">The name of the class to find.</param>
        /// <returns>The match of the class declaration, or an unsuccessful match when none is found.</returns>
        private static Match FindClass(string script, string className)
        {
            if (string.IsNullOrEmpty(script) || string.IsNullOrEmpty(className))
            {
                return Match.Empty;
            }

            // Build the regex without string.Format to avoid
            // interpreting regex braces as format placeholders.
            string pattern = @"\bclass\s+" 
                + Regex.Escape(className) 
                + @"\b[^;{}]*\{";

            MatchCollection matches = Regex.Matches(script, pattern);

            for (int i = 0; i < matches.Count; i++)
            {
                Match match = matches[i];

                if (IsCodePosition(script, match.Index))
                {
                    return match;
                }
            }

            return Match.Empty;
        }


        /// <summary>
        /// Returns true when the supplied character index is outside C# comments and string/character
        /// literals. This prevents a comment such as "// class Example {" from being treated as the
        /// actual class declaration by the class matcher.
        /// </summary>
        private static bool IsCodePosition(string script, int targetIndex)
        {
            bool inLineComment = false;
            bool inBlockComment = false;
            bool inString = false;
            bool inCharacter = false;
            bool isVerbatimString = false;

            for (int i = 0; i < targetIndex; i++)
            {
                char current = script[i];
                char next = i + 1 < targetIndex ? script[i + 1] : '\0';
                char nextNext = i + 2 < targetIndex ? script[i + 2] : '\0';

                if (inLineComment)
                {
                    if (current == '\r' || current == '\n')
                    {
                        inLineComment = false;
                    }
                    continue;
                }

                if (inBlockComment)
                {
                    if (current == '*' && next == '/')
                    {
                        inBlockComment = false;
                        i++;
                    }
                    continue;
                }

                if (inString)
                {
                    if (isVerbatimString)
                    {
                        if (current == '"' && next == '"')
                        {
                            i++;
                        }
                        else if (current == '"')
                        {
                            inString = false;
                        }
                    }
                    else if (current == '\\')
                    {
                        i++;
                    }
                    else if (current == '"')
                    {
                        inString = false;
                    }
                    continue;
                }

                if (inCharacter)
                {
                    if (current == '\\')
                    {
                        i++;
                    }
                    else if (current == '\'')
                    {
                        inCharacter = false;
                    }
                    continue;
                }

                if (current == '/' && next == '/')
                {
                    inLineComment = true;
                    i++;
                }
                else if (current == '/' && next == '*')
                {
                    inBlockComment = true;
                    i++;
                }
                else if ((current == '@' && next == '"') ||
                         (current == '$' && next == '@' && nextNext == '"') ||
                         (current == '@' && next == '$' && nextNext == '"'))
                {
                    inString = true;
                    isVerbatimString = true;
                    if ((current == '$' && next == '@') || (current == '@' && next == '$'))
                    {
                        i += 2;
                    }
                    else
                    {
                        i++;
                    }
                }
                else if (current == '"')
                {
                    inString = true;
                    isVerbatimString = false;
                }
                else if (current == '\'')
                {
                    inCharacter = true;
                }
            }

            return !inLineComment && !inBlockComment && !inString && !inCharacter;
        }

        /// <summary>
        /// Detects the indentation of the line that declares the class.
        /// </summary>
        /// <param name="script">The current content of the script.</param>
        /// <param name="className">The name of the class to find.</param>
        /// <returns>The leading whitespace of the class declaration line, or null.</returns>
        private static string DetectIndentation(string script, string className)
        {
            Match match = FindClass(script, className);

            if (!match.Success)
            {
                return null;
            }

            int lineStart = script.LastIndexOf('\n', match.Index);
            if (lineStart < 0)
            {
                lineStart = script.LastIndexOf('\r', match.Index);
            }
            lineStart++;

            string line = script.Substring(lineStart, match.Index - lineStart);
            Match whitespaceMatch = IndentationRegex.Match(line);

            if (whitespaceMatch.Success)
            {
                return whitespaceMatch.Value;
            }
            
            return null;
        }
    }
}
