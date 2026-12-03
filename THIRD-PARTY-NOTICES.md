# Third-party notices

The full notices ship inside the app (`Synesthesia Audio/Resources/Raw/LICENSES.txt`) and are shown
under **Settings -> About & Sources**.

| Component | Licence | Used for |
|---|---|---|
| EDRDG JMnedict | CC BY-SA 4.0 | Bundled kanji -> romaji name table (modified: personal-name pairs only) |
| GTranslate | MIT | Machine translation of titles and tags |

## CC BY-SA data

`Synesthesia Audio/Resources/Raw/name_readings.tsv.gz` is a **derived work**: a reduced set of
kanji -> romanisation pairs for personal names extracted from JMnedict. It is distributed under
CC BY-SA 4.0, not under the application licence, and no copyright is claimed over it.

An automated CI refresh workflow (`.github/workflows/names-data.yml`) keeps the bundled snapshot
current for releases.

Application code is licensed by the author and is not affected by the ShareAlike term, which
reaches the data rather than the surrounding program.
