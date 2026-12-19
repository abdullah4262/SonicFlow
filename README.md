# SonicFlow

**A multi-user music streaming web app where every feature is powered by a hand-built data structure.**

SonicFlow is a Data Structures & Algorithms (DSA) course project. Instead of relying on built-in collections, the core logic (song lookup, sorted browsing, top charts, playlists, queue and history) runs on data structures implemented from scratch in C#. A built-in **DSA Visualizer** page shows the live state of those structures while you use the app.

---

## Features

- **Accounts**: register and log in with salted PBKDF2 password hashing and cookie authentication
- **Private libraries per user**: favourites, play counts, history, queue and playlists never mix between accounts
- **Import music**: upload MP3, WAV, OGG, M4A, FLAC or AAC files; title, artist, album and duration are read from the file tags
- **Album art**: extracted automatically from the audio file, or upload your own cover (JPG, PNG, WEBP)
- **Streaming player** with seeking, volume, next / previous and playlist repeat
- **Search and sorting**: search by title, artist or album; sort with an AVL tree, Merge Sort or Quick Sort
- **Playlists**: create and delete playlists, add and remove songs
- **Play queue** and **listening history**
- **Top charts**: your most-played songs
- **DSA Visualizer**: inspect the hash table, AVL tree, heap, linked list, queue and stack, plus step-by-step sorting

---

## Data structures used

All structures live in the `SonicFlow.DataStructures` library and are written without using the .NET collection classes for their core logic.

| Structure | Where it is used | Complexity |
|---|---|---|
| **Hash table** (separate chaining, prime capacity, rehashing at load factor 0.75) | Song lookup by ID | Insert / search / delete: O(1) average |
| **AVL tree** (self-balancing BST with LL, RR, LR, RL rotations) | Library sorted by title | Insert / delete / search: O(log n); in-order traversal: O(n) |
| **Max-heap** | Top charts (most played) | Insert / extract: O(log n); peek: O(1); build: O(n) |
| **Circular doubly linked list** | Active playlist, next / previous, repeat mode | Next / previous: O(1) |
| **Queue** | "Play next" queue | Enqueue / dequeue: O(1) |
| **Stack** | Listening history | Push / pop: O(1) |
| **Merge Sort** | Sort by title or artist (stable) | O(n log n), O(n) extra space |
| **Quick Sort** | Sort by title or artist | O(n log n) average, O(n²) worst case |

Each operation records its steps in a `StepLog`, which the visualizer displays.

---

## Tech stack

| Layer | Technology |
|---|---|
| Backend | ASP.NET Core Minimal APIs, C# (.NET 10) |
| Data structures | Class library `SonicFlow.DataStructures` |
| Database | SQLite via `Microsoft.Data.Sqlite` |
| Audio metadata | TagLibSharp |
| Frontend | Vanilla HTML, CSS and JavaScript (no framework) |

---

## Project structure

```
SonicFlow/
├── SonicFlow.DataStructures/     # Hand-written data structures and algorithms
│   ├── SongHashTable.cs
│   ├── AvlTree.cs
│   ├── MaxHeap.cs
│   ├── CircularDoublyLinkedList.cs
│   ├── PlayQueue.cs
│   ├── HistoryStack.cs
│   ├── Sorting.cs
│   ├── Song.cs
│   └── StepLog.cs
└── SonicFlow.Web/                # ASP.NET Core app
    ├── Program.cs                # API endpoints and authentication
    ├── SonicEngine.cs            # Accounts, catalogue, per-user sessions
    ├── Db.cs                     # SQLite helper
    └── wwwroot/                  # Frontend (index.html, css, js)
```

---

## Getting started

### Prerequisites
- [.NET 10 SDK](https://dotnet.microsoft.com/download)

### Run locally

```bash
git clone https://github.com/abdullah4262/SonicFlow.git
cd SonicFlow/SonicFlow/SonicFlow.Web
dotnet run
```

Open **http://localhost:5100** in your browser, create an account, and import some audio files with the import button.

> **Note:** The database and music files are not included in this repository. The `Data/` and `Media/` folders are created automatically the first time you run the app.

---

## API overview

All routes under `/api` (except `/api/auth/*`) require a signed-in user.

| Area | Endpoints |
|---|---|
| Auth | `POST /api/auth/register`, `/login`, `/logout`, `GET /api/auth/me` |
| Library | `GET /api/songs?q=&sort=`, `POST /api/songs/import`, `DELETE /api/songs/{id}` |
| Media | `GET /api/songs/{id}/stream`, `GET` / `POST /api/songs/{id}/cover` |
| Favourites | `POST /api/songs/{id}/favourite` |
| Playlists | `GET` / `POST /api/playlists`, `GET` / `DELETE /api/playlists/{id}`, add / remove songs |
| Player | `POST /api/player/start`, `/next`, `/previous`, `/repeat` |
| Queue and history | `GET` / `POST` / `DELETE /api/queue`, `GET /api/history` |
| Charts | `GET /api/charts` |
| Visualizer | `GET /api/dsa/{hash\|avl\|heap\|list\|queue\|stack}`, `GET /api/dsa/sort` |

---

## Design notes

- **Per-user sessions**: every signed-in user gets their own set of data structures, built from the shared song catalogue.
- **Thread safety**: shared state is protected with a lock.
- **Portable storage**: the database stores only audio file names, so the project folder can be moved without breaking playback.
- **Security**: passwords are hashed with PBKDF2 (SHA-256, 100,000 iterations, random salt) and compared in constant time.

---

## Screenshots

![Linked List Screenshot](screenshots/linkedList.png)

![Stack Screenshot](screenshots/stack.png)

![Queue Screenshot](screenshots/queue.png)

![Max Heap Screenshot](screenshots/maxHeap.png)

---

## Author

**Choudhry Abdullah**: DSA course project

GitHub: [@abdullah4262](https://github.com/abdullah4262)