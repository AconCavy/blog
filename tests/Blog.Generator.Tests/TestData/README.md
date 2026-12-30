GFM specification examples
==========================

`gfm-spec.txt` is an unmodified copy of the official GFM specification, containing
all 672 examples in original order. The pinned source is
https://github.com/github/cmark-gfm/blob/828322d1ee4facdab56f0d3edccb13e9af90dcd2/test/spec.txt
(SHA-256 `7d8e5814befec287ac116786d81ff14e0adc9b13295b4494649e995408fd871c`).
The published specification is https://github.github.com/gfm/; its HTML has
677 examples and differs from this source, as noted in
https://github.com/github/cmark-gfm/issues/288. Example numbers here refer to
the pinned `spec.txt`, not to the published HTML.

The test reads the pinned specification directly and extracts its examples at
runtime. The specification's `→` tab markers are replaced with literal tabs,
as in the upstream test runner; all other example text is preserved.
The two `disabled` examples in the Task list section are included and tested
with the task list extension, despite being skipped by the upstream runner.
All other examples use exactly the extension named on their opening fence;
no extension and no tag filtering are used for unmarked examples.

Published GFM specification examples
------------------------------------

`gfm-public.html` is the unmodified page at https://github.github.com/gfm/,
retrieved 2026-12-30. It identifies itself as version 0.29-gfm (2019-04-06).
Its SHA-256 is `b153d814fdfc8624bb6da7449162c1cd707a637f7d1c1b636eb44b9cf63fa220`.
It includes 677 numbered examples, including examples not present in the pinned
`spec.txt`. The two sets are tested independently; their example numbers differ.

`gfm-public-examples.json` contains the numbered examples extracted from that
HTML. Regenerate it with Python 3.9 or later from the repository root:

```powershell
python tests\Blog.Generator.Tests\TestData\extract-gfm-public.py
```

The extractor checks the source hash and consecutive example numbers, decodes
the HTML entities once, retains the text of the space-marking spans, and changes
the displayed `→` tab markers into literal tabs. It records the containing
section and assigns its extension: table, tasklist, strikethrough, autolink,
or tagfilter. Examples outside those sections use no extensions or tag filter,
matching the isolated-extension convention used by the `spec.txt` tests. The
JSON and original HTML are also compared by an independent test.

The CommonMark specification is copyright © 2014–2015 John MacFarlane and is
licensed under Creative Commons Attribution-ShareAlike 4.0 International
(https://creativecommons.org/licenses/by-sa/4.0/). The GFM specification is
based on it and is also distributed under CC BY-SA 4.0. The specification
is provided under the same license. See the upstream notices at
https://github.com/github/cmark-gfm/blob/828322d1ee4facdab56f0d3edccb13e9af90dcd2/COPYING.