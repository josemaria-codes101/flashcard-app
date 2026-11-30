using System.Text.RegularExpressions;
using FlashcardApp.Models;

namespace FlashcardApp.Services;

/// <summary>One quiz in progress: a list of cards, the position, and the outcomes so far.</summary>
public class QuizSession
{
    private readonly List<Flashcard> _cards;
    private readonly List<(int CardId, bool Correct)> _outcomes = new();

    public QuizSession(Subject subject, IEnumerable<Flashcard> cards)
    {
        Subject = subject;
        _cards = cards.ToList();
    }

    public Subject Subject { get; }
    public int Total => _cards.Count;
    public int Position => _outcomes.Count;
    public bool IsComplete => Position >= Total;
    public int CorrectCount => _outcomes.Count(o => o.Correct);
    public IReadOnlyList<(int CardId, bool Correct)> Outcomes => _outcomes;

    public Flashcard Current =>
        IsComplete ? throw new InvalidOperationException("The quiz is already complete.") : _cards[Position];

    /// <summary>Compares the typed answer with the stored answer.</summary>
    public bool CheckAnswer(string? given) => AnswersMatch(Current.Answer, given);

    /// <summary>Stores the result for the current card and moves to the next one.</summary>
    public void Record(bool correct) => _outcomes.Add((Current.Id, correct));

    /// <summary>Ignores letter case, leading/trailing spaces and repeated inner spaces.</summary>
    public static bool AnswersMatch(string expected, string? given)
    {
        static string Norm(string s) => Regex.Replace(s.Trim(), @"\s+", " ");
        return Norm(expected).Equals(Norm(given ?? ""), StringComparison.OrdinalIgnoreCase);
    }
}

/// <summary>Creates quizzes (random card order) and saves their results.</summary>
public class QuizService
{
    private readonly FlashcardService _cards;
    private readonly Random _rng;
    private readonly bool _shuffle;

    public QuizService(FlashcardService cards, Random? rng = null, bool shuffle = true)
    {
        _cards = cards;
        _rng = rng ?? new Random();
        _shuffle = shuffle;
    }

    public QuizSession Start(int subjectId, int? count = null)
    {
        var subject = _cards.GetSubject(subjectId) ?? throw new ValidationException("Subject not found.");
        var all = _cards.GetCards(subjectId).ToList();
        if (all.Count == 0) throw new ValidationException("This subject has no flashcards to study.");

        int n = count ?? all.Count;
        if (n < 1 || n > all.Count)
            throw new ValidationException($"Number of questions must be between 1 and {all.Count}.");

        if (_shuffle)   // Fisher-Yates shuffle
            for (int i = all.Count - 1; i > 0; i--)
            {
                int j = _rng.Next(i + 1);
                (all[i], all[j]) = (all[j], all[i]);
            }
        return new QuizSession(subject, all.Take(n));
    }

    /// <summary>Saves the result. Returns null if no question was answered.</summary>
    public QuizResult? Finish(QuizSession session) =>
        session.Outcomes.Count == 0 ? null : _cards.CommitQuiz(session.Subject.Id, session.Outcomes);
}
