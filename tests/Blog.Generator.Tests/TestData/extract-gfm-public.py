import hashlib
import json
from html.parser import HTMLParser
from pathlib import Path


DIRECTORY = Path(__file__).resolve().parent
SOURCE_HASH = "b153d814fdfc8624bb6da7449162c1cd707a637f7d1c1b636eb44b9cf63fa220"
EXTENSIONS = {
    "tables-extension-": "table",
    "task-list-items-extension-": "tasklist",
    "strikethrough-extension-": "strikethrough",
    "autolinks-extension-": "autolink",
    "disallowed-raw-html-extension-": "tagfilter",
}


class ExampleParser(HTMLParser):
    def __init__(self):
        super().__init__(convert_charrefs=True)
        self.section = None
        self.example = None
        self.depth = 0
        self.field = None
        self.examples = []

    def handle_starttag(self, tag, attrs):
        attrs = dict(attrs)
        if tag == "h2":
            self.section = attrs.get("id")
        if tag == "div":
            if self.example is not None:
                self.depth += 1
            elif attrs.get("class") == "example":
                number = int(attrs["id"].removeprefix("example-"))
                if number != len(self.examples) + 1:
                    raise ValueError(f"Unexpected example number: {number}")
                self.example = {
                    "number": number,
                    "section": self.section,
                    "extension": EXTENSIONS.get(self.section, ""),
                }
                self.depth = 1
        if self.example is not None and tag == "code":
            language = attrs.get("class")
            if language not in ("language-markdown", "language-html"):
                raise ValueError(f"Unexpected code class in example {self.example['number']}: {language}")
            self.field = language.removeprefix("language-")
            if self.field in self.example:
                raise ValueError(f"Duplicate {self.field} in example {self.example['number']}")
            self.example[self.field] = ""
        elif self.field is not None and tag != "code":
            if tag != "span" or attrs != {"class": "space"}:
                raise ValueError(f"Unexpected tag inside example {self.example['number']}: {tag} {attrs}")

    def handle_data(self, data):
        if self.field is not None:
            self.example[self.field] += data.replace("→", "\t")

    def handle_endtag(self, tag):
        if self.field is not None and tag == "code":
            self.field = None
        if self.example is not None and tag == "div":
            self.depth -= 1
            if self.depth == 0:
                if "markdown" not in self.example or "html" not in self.example:
                    raise ValueError(f"Missing code in example {self.example['number']}")
                self.examples.append(self.example)
                self.example = None


def main():
    source = (DIRECTORY / "gfm-public.html").read_bytes()
    if hashlib.sha256(source).hexdigest() != SOURCE_HASH:
        raise ValueError("The source HTML does not match the pinned SHA-256")
    parser = ExampleParser()
    parser.feed(source.decode("utf-8"))
    parser.close()
    if parser.example is not None or len(parser.examples) != 677:
        raise ValueError(f"Expected 677 complete examples, found {len(parser.examples)}")
    output = json.dumps(parser.examples, ensure_ascii=False, indent=2) + "\n"
    (DIRECTORY / "gfm-public-examples.json").write_bytes(output.encode("utf-8"))
    print(f"Extracted {len(parser.examples)} examples")


if __name__ == "__main__":
    main()