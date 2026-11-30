using FlashcardApp.Data;
using FlashcardApp.Models;

namespace FlashcardApp.Services;

/// <summary>Thrown when user input breaks a business rule. The UI shows the message to the user.</summary>
public class ValidationException : Exception
{
    public ValidationException(string message) : base(message) { }
}

/// <summary>Per-subject progress summary used by the Progress screen.</summary>
public record SubjectStats(Subject Subject, int CardCount, int Attempts, double AccuracyPercent);

/// <summary>Business logic for subjects and flashcards (create, read, update, delete, search, stats).</summary>
public class FlashcardService
{
    public const int MaxSubjectLength = 40;
    public const int MaxTextLength = 200;

    private readonly IDataStorage _storage;
    private readonly DataStore _data;

    public FlashcardService(IDataStorage storage)
    {
        _storage = storage;
        _data = storage.Load();
    }

    // ---------- Subjects ----------
    public IReadOnlyList<Subject> Subjects =>
        _data.Subjects.OrderBy(s => s.Name, StringComparer.OrdinalIgnoreCase).ToList();

    public Subject? GetSubject(int id) => _data.Subjects.FirstOrDefault(s => s.Id == id);

    public Subject AddSubject(string? name)
    {
        var clean = Clean(name, "Subject name", MaxSubjectLength);
        EnsureSubjectNameFree(clean, null);
        var subject = new Subject { Id = _data.NextId++, Name = clean };
        _data.Subjects.Add(subject);
        _storage.Save(_data);
        return subject;
    }

    public void RenameSubject(int id, string? newName)
    {
        var subject = GetSubject(id) ?? throw new ValidationException("Subject not found.");
        var clean = Clean(newName, "Subject name", MaxSubjectLength);
        EnsureSubjectNameFree(clean, id);
        subject.Name = clean;
        _storage.Save(_data);
    }

    /// <summary>Deletes a subject and all its cards. Past quiz results are kept.</summary>
    public int DeleteSubject(int id)
    {
        var subject = GetSubject(id) ?? throw new ValidationException("Subject not found.");
        int removed = _data.Cards.RemoveAll(c => c.SubjectId == id);
        _data.Subjects.Remove(subject);
        _storage.Save(_data);
        return removed;
    }

    // ---------- Flashcards ----------
    public IReadOnlyList<Flashcard> GetCards(int subjectId) =>
        _data.Cards.Where(c => c.SubjectId == subjectId).OrderBy(c => c.Id).ToList();

    public Flashcard? GetCard(int id) => _data.Cards.FirstOrDefault(c => c.Id == id);

    public int TotalCards => _data.Cards.Count;

    public Flashcard AddCard(int subjectId, string? question, string? answer)
    {
        if (GetSubject(subjectId) == null) throw new ValidationException("Subject not found.");
        var q = Clean(question, "Question", MaxTextLength);
        var a = Clean(answer, "Answer", MaxTextLength);
        EnsureQuestionFree(subjectId, q, null);
        var card = new Flashcard { Id = _data.NextId++, SubjectId = subjectId, Question = q, Answer = a };
        _data.Cards.Add(card);
        _storage.Save(_data);
        return card;
    }

    public void UpdateCard(int id, string? question, string? answer)
    {
        var card = GetCard(id) ?? throw new ValidationException("Card not found.");
        var q = Clean(question, "Question", MaxTextLength);
        var a = Clean(answer, "Answer", MaxTextLength);
        EnsureQuestionFree(card.SubjectId, q, id);
        card.Question = q;
        card.Answer = a;
        _storage.Save(_data);
    }

    public void DeleteCard(int id)
    {
        var card = GetCard(id) ?? throw new ValidationException("Card not found.");
        _data.Cards.Remove(card);
        _storage.Save(_data);
    }

    /// <summary>Case-insensitive search of questions and answers across all subjects.</summary>
    public IReadOnlyList<Flashcard> Search(string? keyword)
    {
        var k = (keyword ?? "").Trim();
        if (k.Length == 0) throw new ValidationException("Search text cannot be empty.");
        return _data.Cards
            .Where(c => c.Question.Contains(k, StringComparison.OrdinalIgnoreCase) ||
                        c.Answer.Contains(k, StringComparison.OrdinalIgnoreCase))
            .OrderBy(c => c.Id).ToList();
    }

    // ---------- Quiz results & statistics ----------
    public IReadOnlyList<QuizResult> Results => _data.Results.OrderByDescending(r => r.TakenAt).ToList();

    /// <summary>Records card statistics and a QuizResult after a quiz. Called by QuizService.</summary>
    public QuizResult CommitQuiz(int subjectId, IReadOnlyList<(int CardId, bool Correct)> outcomes)
    {
        var subject = GetSubject(subjectId) ?? throw new ValidationException("Subject not found.");
        foreach (var (cardId, correct) in outcomes)
        {
            var card = GetCard(cardId);
            if (card == null) continue;
            if (correct) card.TimesCorrect++; else card.TimesWrong++;
        }
        var result = new QuizResult
        {
            Id = _data.NextId++,
            SubjectId = subjectId,
            SubjectName = subject.Name,
            TakenAt = DateTime.Now,
            Total = outcomes.Count,
            Correct = outcomes.Count(o => o.Correct)
        };
        _data.Results.Add(result);
        _storage.Save(_data);
        return result;
    }

    public IReadOnlyList<SubjectStats> GetSubjectStats() =>
        Subjects.Select(s =>
        {
            var cards = GetCards(s.Id);
            int attempts = cards.Sum(c => c.Attempts);
            int right = cards.Sum(c => c.TimesCorrect);
            return new SubjectStats(s, cards.Count, attempts, attempts == 0 ? 0 : Math.Round(100.0 * right / attempts, 1));
        }).ToList();

    /// <summary>Adds demo subjects and cards (skips anything that already exists). Returns cards added.</summary>
    public int SeedSampleData()
    {
        var sample = new (string Subject, (string Q, string A)[] Cards)[]
        {
            ("Biology", new[]
            {
                ("What is the powerhouse of the cell?", "Mitochondria"),
                ("What molecule carries genetic information?", "DNA"),
                ("What process do plants use to make food from sunlight?", "Photosynthesis"),
            }),
            ("Mathematics", new[]
            {
                ("What is the value of 7 x 8?", "56"),
                ("What is the square root of 144?", "12"),
                ("How many degrees are in a right angle?", "90"),
            }),
            ("C# Basics", new[]
            {
                ("Which keyword defines a class that cannot be instantiated directly?", "abstract"),
                ("Which collection type stores key/value pairs?", "Dictionary"),
                ("What does the 'static' keyword mean on a method?", "It belongs to the type, not an instance"),
            }),
        };

        int added = 0;
        foreach (var (name, cards) in sample)
        {
            var subject = _data.Subjects.FirstOrDefault(s => s.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
                          ?? AddSubject(name);
            foreach (var (q, a) in cards)
            {
                try { AddCard(subject.Id, q, a); added++; }
                catch (ValidationException) { /* already present */ }
            }
        }
        return added;
    }

    // ---------- Validation helpers ----------
    private static string Clean(string? value, string field, int max)
    {
        var text = (value ?? "").Trim();
        if (text.Length == 0) throw new ValidationException($"{field} cannot be empty.");
        if (text.Length > max) throw new ValidationException($"{field} cannot be longer than {max} characters.");
        return text;
    }

    private void EnsureSubjectNameFree(string name, int? ignoreId)
    {
        if (_data.Subjects.Any(s => s.Id != ignoreId && s.Name.Equals(name, StringComparison.OrdinalIgnoreCase)))
            throw new ValidationException($"A subject named '{name}' already exists.");
    }

    private void EnsureQuestionFree(int subjectId, string question, int? ignoreId)
    {
        if (_data.Cards.Any(c => c.SubjectId == subjectId && c.Id != ignoreId &&
                                 c.Question.Equals(question, StringComparison.OrdinalIgnoreCase)))
            throw new ValidationException("That question already exists in this subject.");
    }
}
