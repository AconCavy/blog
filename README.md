# Blog

<https://blog.aconcavy.dev>

MarkdownからHTMLを生成する静的サイトジェネレーターです。実行時には.NET標準ライブラリやASP.NET CoreなどのMicrosoft公式ライブラリを利用し、ユニットテストにはNUnitを使用します。生成したサイトはGitHub Pagesで公開します。

## 環境

- .NET SDK 11

## プロジェクト構成

- `src/Blog`: サイト本体、テーマ、ビルド／プレビューCLI
- `src/Blog.Markdown`: 自作MarkdownパーサーとHTMLレンダラー
- `src/Blog.Generator`: コンテンツ読み込み、ページ・フィード・サイトマップ生成、プレビューサーバー
- `tests/Blog.Markdown.Tests`、`tests/Blog.Generator.Tests`: NUnitによるユニットテスト

3つのプロジェクトは独立しており、ジェネレーターはMarkdownパーサーに依存しません。サイト本体がそれぞれを組み合わせます。

## 設定とテンプレート

サイトの設定は`src/Blog/settings.yml`、テーマ固有の既定値は`src/Blog/theme/themesettings.yml`に記述します。サイト設定の値がテーマ設定より優先されます。パスは設定ファイルからの相対パスです。

HTMLは`src/Blog/theme/templates`のテンプレートで構成します。ページテンプレートは`index.html`、`post.html`、`posts.html`、`tags.html`、`tag.html`で、共通レイアウトと部品は`_layout.html`や`_post-preview.html`などの部分テンプレートです。CSSや画像などの静的ファイルは`src/Blog/theme/input`から出力先へコピーします。

テンプレートは`{{name}}`でHTMLエスケープ、`{{{name}}}`または`{{&name}}`で生HTMLを出力します。`{{#name}}...{{/name}}`は値／一覧の繰り返し、`{{^name}}...{{/name}}`は未設定時、`{{>partial}}`は部分テンプレートです。Markdownから変換したHTMLを出力する場所では生HTML構文を使用します。

## ビルド

```sh
dotnet build Blog.sln
dotnet test Blog.sln
dotnet run --project src/Blog/Blog.csproj -- build
```

テストは`dotnet test Blog.sln`で実行します。

既定設定ファイルは`src/Blog/settings.yml`で、生成先は`src/Blog/output`です。設定内のパスは設定ファイルからの相対パスです。CLIの`--output`で出力先を変える場合、そのパスはプロジェクトルートから解決されます。独自の設定ファイルは`--settings`で選べます。

```sh
dotnet run --project src/Blog/Blog.csproj -- build --output ./site
```

```sh
dotnet run --project src/Blog/Blog.csproj -- build --settings ./src/Blog/settings.yml
```

記事は`input/posts`以下のMarkdownファイルです。ファイル先頭のFront Matterには`Title`、`Published`、`Updated`、`Tags`を記述します。

## プレビュー

Windowsでは`scripts/preview.cmd`、macOS／Linuxでは`scripts/preview.sh`を実行します。ブラウザーで<http://localhost:5080>を開いてください。

```sh
dotnet run --project src/Blog/Blog.csproj -- preview
```

ポートを変える場合は`--port`を指定します。

```sh
dotnet run --project src/Blog/Blog.csproj -- preview --port 5081
```

## デプロイ

`main`ブランチへのpush時にGitHub Actionsが.NET 11でサイトを生成し、GitHub Pagesへデプロイします。
