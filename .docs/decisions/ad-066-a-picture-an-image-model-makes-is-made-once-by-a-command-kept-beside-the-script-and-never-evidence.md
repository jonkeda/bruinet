# AD-066: A Picture An Image Model Makes Is Made Once, By A Command, Kept Beside The Script, And Is Never Evidence

**Decided:** a slide's picture may be made by an image model (`Generate`), on these terms.

1. **Made by a command, not by the video.** `bruinet video images` asks the model; making a video, checking a script
   and drawing slides never do. A picture not made yet is a warning and a placeholder, not a call.
2. **Kept beside the script and committed.** The picture is stored in `images/`, named after a hash of what it was
   asked for (the prompt with the script's style, and the `From` picture's bytes). The model's name is not part of
   the hash: a new model does not make every picture again.
3. **No text in it.** Every prompt asks for a picture without text, letters or numbers; what a slide says is said in
   its words.
4. **Never evidence.** A made picture illustrates; what the app does is shown by a recording, a screenshot or a file
   of the repository. A person looks at each picture before it is committed.

**Why:** a model gives a different picture each time and costs money per call, so a video made twice from the same
script would differ and cost twice; a committed picture is the one a person looked at, and a video is made the same
on any machine without a key. Models draw text badly and a picture with words beside a voice says two things at once.
A picture that looks like the app but was drawn by a model would show what the app does not do.

**Ruled out:**
- asking the model while a video is recorded or made, or in a check;
- a cache outside the repository, or one keyed by the model;
- a slide that relies on text inside a made picture;
- a made picture standing for a screen of the app, or as where a claim of the brief is shown.

**Broken when:** `bruinet video slides` or a recording makes a network call to the image endpoint; a video's slide
shows a picture that is not in `images/`; a picture is made again after only the deployment changed.
