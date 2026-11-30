# Flashcard Learning Application (Group 19)

A C# (.NET 8) **console application** for creating question-and-answer flashcards, organising them by
subject, and testing your knowledge with scored quizzes. Built for the C# Software Engineering Group Project.

## Features
- Create, rename and delete **subjects**
- Add, edit, delete and list **flashcards** per subject
- **Search** questions and answers (case-insensitive)
- **Quiz mode**: choose subject and number of questions, random order, typed answers, instant feedback,
  score and percentage, `/quit` to stop early, "my answer was right" override for differently-worded answers
- **Progress**: accuracy per subject and recent quiz history
- Data saved automatically to `flashcards.json` (atomic save, corrupt-file recovery)
- Built-in **sample data** (Biology, Mathematics, C# Basics) for a quick demo

## Requirements
.NET 8 SDK (https://dotnet.microsoft.com/download) - Windows, macOS or Linux. No other packages needed.

## Build and run
```bash
dotnet build
dotnet run --project src/FlashcardApp                 # data file: ./flashcards.json
dotnet run --project src/FlashcardApp -- mydata.json  # optional custom data file
```
Tip: choose option **5** in the main menu to load sample data, then try **3** (Study).

## Run the tests
```bash
dotnet run --project tests/FlashcardApp.Tests
```
Runs 54 unit, integration, system and acceptance tests and writes `test-results.csv`
(exit code 0 = all passed). The runner has no external dependencies.

## Project structure
```
FlashcardApp.sln
src/FlashcardApp/
  Program.cs                  composition root (wires the layers together)
  Models/Models.cs            Subject, Flashcard, QuizResult, DataStore
  Data/JsonDataStorage.cs     IDataStorage + JSON file implementation   (DATA layer)
  Services/FlashcardService.cs  validation, CRUD, search, statistics    (BUSINESS layer)
  Services/QuizService.cs       QuizService + QuizSession               (BUSINESS layer)
  UI/ConsoleUi.cs             menus and prompts only                     (PRESENTATION layer)
tests/FlashcardApp.Tests/     test runner (UT / IT / ST / AT cases)
docs/                         diagrams and test results used in the report
```

## Team workflow (Git)
`main` is always buildable. Each member works on a feature branch (`feature/<name>`), commits often with
clear messages, and merges through a pull request reviewed by another member.
