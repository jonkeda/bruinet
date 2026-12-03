# AD-052: Recorded HTTP Has One Format, And A Whole Exchange Is Its Second Kind

Bruinet has **one file format for recorded HTTP**: HTTP replay's recording (`HttpRecording`, `Kind: http`). It holds
two kinds of exchange.

| | A replay exchange (version 1) | A whole exchange (version 2, `Whole: true`) |
|---|---|---|
| Of | A call the app under test makes to another service | A request to the app itself, and its answer |
| For | Answering that call again without the service | Saying that two apps answer the same: the old and the new app of a migration |
| Request | What matching needs | The target with its escapes, every header in order, the body byte for byte |
| Answer | What replay sends back: joined headers, the body as text | Every header with its repeats, the body byte for byte, the rows it left |
| Secrets | Redacted; a recording that still holds a key is not saved | Nothing redacted: a cookie is part of what is compared |
| Made by | `HttpReplaySession` and its handler, or the recording proxy | `HttpWholeExchange.Send`, over a socket |
| Review | Status and body | Also the target, both header lists, the request's body and the rows: the diff says every one the hash sees |

A version 1 file is read and written exactly as before, and its accepted hash does not change. A whole exchange adds
fields beside the existing ones (`Target`, `RequestHeaderList`, `ResponseHeaderList`, `StateAfter`); where a header
list is there it is the truth, and what replay reads (`ResponseHeaders`) is filled from it.

A whole exchange is sent **as it is written down**: no client library is in between, so nothing resolves an escape,
follows a redirect, keeps a cookie or decompresses a body. A request that cannot go out as written (a line end in a
header, a space in the target, a character that is no byte) is refused. The answer ends where it says it ends: its
length, its last part, or the end of the connection; an answer that is not whole is refused, not kept.

What is left out or loose is a short list, and nothing else is:

| Left out | Why |
|---|---|
| The server's own headers: `Date`, `Server`, `Connection`, `Keep-Alive` (`ServerHeaders`) | A server adds them, not the app |
| The HTTP version and the words after the status (`302 FOUND`) | The server's too |
| An answer that only says "go on" (100), and what trails the last part of a body sent in parts | Not the answer |

| Loose | How |
|---|---|
| A header's name | Compared without case |
| The order of headers with different names | Not compared; the order of one name's repeats is |
| A header whose value depends on the machine (`NamedOnlyHeaders`) | Stored and compared by name, value `~` |
| A header whose value is a set (`SetHeaders`, `Allow`) | Stored sorted |
| A text file of a checkout (`TextFileTargets`): a 200 answer with a text content type | Line ends stored as line feeds, its length by name |

A whole recording is the same bytes on every machine: it is written with line feeds.

A migration's recorded exchanges are whole recordings, one exchange per file (`bruinet migrate exchanges`).

**Why:** a migration needs the old app's whole answer as its oracle, and replay's recording could not hold it: a
spike on fourteen requests found the cookie redacted, repeated headers joined into a line that cannot be split again,
the length of a `HEAD` answer and the rows lost, escaped addresses rewritten before they were sent, and a review
that passed with every `Set-Cookie` changed by hand. The first example kept its exchanges in a format of its own
beside this one. Two formats for recorded HTTP are two readers, two reviews and two guides; the owner chose one.

**Ruled out:**
- a second format for a migration's exchanges: it would hold everything from the start, and every later tool would
  have to read both;
- changing what a version 1 file holds or how it hashes: every accepted recording of every suite would change;
- making the replay handler or the recording proxy faithful: the handler is an `HttpClient`, which rewrites
  addresses and joins headers by design, and the proxy is WireMock's;
- redaction for whole exchanges: a redacted cookie cannot be compared, and a whole recording is of a test instance
  with test data;
- a whole exchange for a call to a real service: its secrets would be written.

**Broken when:** a whole recording is made of a real service or holds real data; a version 1 recording's bytes or
hash change without its calls changing; a review accepts a whole exchange whose header or row changed; the whole
recorder gets a client library, a redirect or a cookie jar; a comparison of whole exchanges has a part that no test
makes fail; or a second format for recorded HTTP appears.
