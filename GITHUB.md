# Publishing Mech-Mode

Open a terminal in this directory. This directory is the Unity project root.

For a reproducible Unity checkout, track:

- `Assets/` including every accompanying `.meta` file
- `Packages/` and `ProjectSettings/`
- `Tools/` where redistribution is permitted
- `README.md`, `PLAY.txt`, `GITHUB.md`, `.gitignore` and the relevant JSON reports in `Logs/`

Unity regenerates `Library/` and other local caches. Windows builds can be
distributed separately as GitHub Release attachments if you have permission.
Raw mobile packages, device snapshots and the workspace's `Tu-lieu/` and
`.work50/` directories should stay outside this repository.

## Asset rights

Some runtime resources were derived from the original game. Check the rights
to redistribute models, textures, audio, fonts and other third-party material
before publishing. For a public source-only repository, publish your own code
and documentation and omit third-party assets without redistribution rights.
Such a repository will need replacement assets before it can run. A private
repository also requires appropriate permission for material shared with others.

## First commit

After reviewing the files and removing any private information, run these
commands from this directory if it is not already a Git repository.

```powershell
git init
git add .
git status
git commit -m "Initial Mech-Mode Unity project"
```

Create an empty repository on GitHub and add its URL as the origin before
pushing. Review the staged files first with `git diff --cached --stat`.
