using System.Text;
using FlashcardApp.Data;
using FlashcardApp.Services;
using FlashcardApp.UI;

// Entry point: wires the three layers together (Data -> Services -> UI) and starts the app.
// Optional argument: path of the JSON data file (default: flashcards.json in the current folder).
Console.OutputEncoding = Encoding.UTF8;
string dataFile = args.Length > 0 ? args[0] : "flashcards.json";

var storage = new JsonDataStorage(dataFile);
var flashcards = new FlashcardService(storage);
var quiz = new QuizService(flashcards);
new ConsoleUi(flashcards, quiz, Console.In, Console.Out).Run();
