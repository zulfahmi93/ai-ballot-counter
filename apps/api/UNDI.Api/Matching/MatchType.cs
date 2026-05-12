namespace UNDI.Api.Matching;

public enum MatchType
{
    NoMatch = 0,
    Exact,
    Fuzzy,        /* Cycle 3.3 */
    Phonetic,     /* Cycle 3.4 */
    PhoneticFuzzy, /* Cycle 3.4 */
    Ambiguous     /* Cycle 3.5 */
}
