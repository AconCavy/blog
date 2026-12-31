# Blog.Generator

`Blog.Generator`は、記事ファイルとテーマを読み込み、静的HTMLサイトを生成するライブラリです。Markdown本文の解析には
`Blog.Markdown`を使い、得られた要素ツリーをHTMLへ描画してテンプレートに渡します。ビルド／プレビューの引数解析と実行フローは
`Blog.Generator.Commands.GeneratorCommand`が担当し、`src/Blog/Program.cs`はこのコマンドを起動します。

## クイックスタート

リポジトリルートからサイトを生成します。

```sh
dotnet run --project src/Blog/Blog.csproj -- build
```

プレビューサーバーを起動する場合:

```sh
dotnet run --project src/Blog/Blog.csproj -- preview
```

既定の設定ファイルは`src/Blog/settings.json`、出力先は`src/Blog/output`、プレビューURLは`http://localhost:5080`です。
`build`と`preview`はいずれも生成処理を実行し、`preview`はその後に出力ディレクトリを配信します。

## CLIオプション

CLIのオーケストレーションは`Blog.Generator.Commands.GeneratorCommand`
にあります。Blogアプリケーションはコンパイル済みRazorテンプレートを含むアセンブリを渡してコマンドを起動し、設定読込、サイト生成、プレビュー起動、Hot
Reload後の再生成はGenerator側で処理します。Hot Reload通知を受け取るためのアセンブリ属性登録のみ`Blog`側に置きます。

```text
Blog [build|preview] [--settings <file>] [--output <directory>] [--port <port>]
```

| オプション             | 説明                                                                                                              |
|------------------------|-------------------------------------------------------------------------------------------------------------------|
| `build` / `preview`    | コマンド。省略時は`build`です。                                                                                   |
| `--settings <file>`    | 読み込むJSONサイト設定ファイル。省略時は`src/Blog/settings.json`です。相対パスはリポジトリルート基準です。        |
| `--output <directory>` | 出力先を一時的に上書きします。相対パスはリポジトリルート基準です。                                                |
| `--port <port>`        | プレビューサーバーのポートを一時的に上書きします。`1`〜`65535`を指定してください。通常`build`では使用されません。 |

例:

```sh
dotnet run --project src/Blog/Blog.csproj -- build --settings ./src/Blog/settings.json --output ./site
dotnet run --project src/Blog/Blog.csproj -- preview --port 5081
```

`--output`と`--port`は設定ファイルを書き換えず、その起動だけに適用されます。

## 設定ファイル

サイト設定は`settings.json`、テーマ既定値はテーマディレクトリ内の`themesettings.json`に記述します。どちらも.NET標準の
`Microsoft.Extensions.Configuration`で読み込みます。テーマ設定を先に読み込み、サイト設定、`Blog_`
接頭辞の環境変数の順に同名キーを上書きします。テーマ設定は省略できますが、サイト設定ファイルは必須です。

パス設定値は`settings.json`のあるディレクトリから解決されます。CLIの`--settings`と`--output`の相対パスだけはリポジトリルート基準です。

### 設定項目

型付き設定の既定値と用途は次のとおりです。

| キー                     | 型             | 既定値              | 説明                                                                         |
|--------------------------|----------------|---------------------|------------------------------------------------------------------------------|
| `InputPath`              | パス           | `../../input`       | 記事と入力アセットのルートディレクトリ。記事は`posts/`以下から読み込みます。 |
| `OutputPath`             | パス           | `output`            | 生成先ディレクトリ。生成時に既存の出力先は削除して作り直します。             |
| `ThemePath`              | パス           | `theme`             | テーマのルート。`templates/`と`input/`をこの下から読み込みます。             |
| `Host`                   | 文字列         | `blog.aconcavy.dev` | 絶対URL生成に使用するホスト名またはURL。                                     |
| `LinksUseHttps`          | 真偽値         | `true`              | `BaseUrl`のスキームをHTTPS（`true`）またはHTTP（`false`）にします。          |
| `SiteTitle`              | 文字列         | `acon.log`          | サイト名。ページタイトルやフィードに使われます。                             |
| `Description`            | 文字列         | `SiteTitle`と同じ   | サイト説明。RSSフィードにも使用します。                                      |
| `Copyright`              | 文字列         | `SiteTitle`と同じ   | 著作権表示用の値。テンプレートから`site.Copyright`で参照できます。           |
| `IndexPageSize`          | 正の整数       | `3`                 | トップページ各ページに表示する記事数。                                       |
| `TagPageSize`            | 正の整数       | `10`                | タグ別ページ各ページに表示する記事数。                                       |
| `FeedSize`               | 正の整数       | `10`                | RSS／Atomに含める記事数。                                                    |
| `FeedRss`                | 真偽値         | `true`              | `feed.rss`を生成するかどうか。                                               |
| `FeedAtom`               | 真偽値         | `true`              | `feed.atom`を生成するかどうか。                                              |
| `DateTimeDisplayCulture` | 文化名         | `ja-JP`             | 表示用日付のカルチャ。無効な名前の場合はInvariant Cultureを使います。        |
| `DateFormat`             | .NET書式文字列 | `D`                 | 日付表示書式。`.NET`のカスタム／標準書式に従います。                         |
| `PreviewPort`            | 正の整数       | `5080`              | プレビューサーバーのポート。CLIの`--port`で一時上書きできます。              |

型付き設定の数値は正の整数として読み取られます。不正値または`0`以下の値は既定値に戻ります。`Host`と`LinksUseHttps`
から生成される絶対URLはテンプレート用の`site.BaseUrl`で参照できます。

### 設定例

```json
{
  "Site": {
    "InputPath": "../../input",
    "OutputPath": "output",
    "ThemePath": "theme",
    "Host": "blog.example.com",
    "LinksUseHttps": true,
    "SiteTitle": "Example Blog",
    "Description": "Notes about software",
    "Copyright": "Example Blog",
    "IndexPageSize": 5,
    "TagPageSize": 12,
    "FeedSize": 20,
    "FeedRss": true,
    "FeedAtom": true,
    "DateTimeDisplayCulture": "ja-JP",
    "DateFormat": "yyyy年M月d日",
    "PreviewPort": 5080
  }
}
```

設定キーは`Site`セクション以下に置きます。環境変数では`Blog_`の後に`Site__`とキー名を続け、階層の区切りに`__`を使います。例えば
`Blog_Site__Host=blog.example.com`で`Host`を上書きできます。CLIの`--output`と`--port`は、環境変数やJSON設定より優先されます。

設定ファイルの独自キーも`Site`以下に追加できます。配列やネストした設定は標準Configurationの階層として読み込まれ、テンプレートモデルの
`site`にも反映されます。大文字・小文字は区別されません。

ホストアプリケーションから使う場合は、`SiteSettings.Load(IConfiguration, settingsPath)`へ標準の`IConfiguration`を渡せます。この
overloadではプロバイダーの構成と優先順位を呼び出し側で指定します。ファイルパスを渡すoverloadは、テーマJSON、サイトJSON、
`Blog_`環境変数を上記の順で構成します。

## 記事の入力

`InputPath/posts/`以下の`.md`ファイルを再帰的に読み込みます。Front Matterはサイト設定とは別にYAML形式で、ファイル先頭に
`---`を置き、閉じる行にも`---`（または`...`）を置きます。

```markdown
---
Title: 記事タイトル
Published: 2026-12-31
Updated: 2027-01-02
Tags: [C#, .NET]
Lead: 冒頭に表示する短い説明です。
---

本文をMarkdownで記述します。
```

| Front Matterキー | 説明                                                                             |
|------------------|----------------------------------------------------------------------------------|
| `Title`          | 記事タイトル。省略時はMarkdownファイル名を使います。                             |
| `Published`      | 公開日時。日時として解析できない場合や省略時はファイルの最終更新時刻を使います。 |
| `Updated`        | 更新日時。省略または解析できない場合は未設定です。                               |
| `Tags`           | タグのリスト。`[one, two]`またはカンマ区切りで記述できます。                     |
| `Lead`           | 任意のMarkdown説明文。記事モデルの`leadHtml`として描画済みHTMLが提供されます。   |

記事slugは拡張子を除いたファイル名から作ります。ASCII英数字以外の連続部分はハイフンに置き換え、英字は小文字化します。同じslugになる記事が複数ある場合は生成を中止します。
`posts/`内のディレクトリに`_directory.json`を置き、`{"Excluded": true}`とするとそのディレクトリ以下の記事を除外します。

記事ページのルートは`/posts/{slug}/`です。`posts/assets/`の内容は出力先の`assets/`へコピーされ、Markdown内の`assets/...`と
`./assets/...`のURLは`/assets/...`へ解決されます。

## テーマとテンプレート

テーマのディレクトリ構成は次のとおりです。

```text
theme/
  themesettings.json
  input/                 # CSS、画像などの静的ファイル
  templates/
    _layout.cshtml       # 全ページ共通レイアウト
    index.cshtml
    post.cshtml
    posts.cshtml
    tags.cshtml
    tag.cshtml
    _head.cshtml         # ほかの部分テンプレートも配置可能
```

生成器はページ内容をページテンプレートで描画し、その結果を`Model.content`として`_layout.cshtml`へ渡します。Razorテンプレートは
ホストアプリケーションのRazor SDKでビルド時にコンパイルし、そのアセンブリを`SiteGenerator`または`GeneratorCommand`へ渡します。
`Blog.Generator`はアプリケーション固有のテンプレート資材を含まず、渡されたアセンブリ内のビューを描画します。任意の外部テーマディレクトリに置いた
`.cshtml`
はテンプレートとして実行されません。`ThemePath`は`themesettings.json`と`input/`の静的ファイルを指定します。
`Blog.Generator`はASP.NET Core共有フレームワークを使いますが、テンプレート描画のためにHTTPサーバーを起動することはありません。
`theme/input/`以下は出力先のルートへ再帰的にコピーされます。出力先は入力ディレクトリまたはテーマディレクトリ自身、およびその配下にはできません。既存の出力先を削除して作り直すため、出力先の指定には注意してください。

### Razorテンプレート

Razorテンプレートには`@model dynamic`を宣言し、モデルを`Model`から参照します。値は`Model.page.title`のようにC#式で出力でき、
`@if`、`@foreach`など通常のRazor構文も利用できます。部分テンプレートは
`@await Html.PartialAsync("_post-preview", (object)post)`のように呼び出します。`.cshtml`を変更したときにプレビュー上の生成HTMLも更新するには、
`dotnet watch --project src/Blog/Blog.csproj run -- preview`で起動します。Hot Reload適用後、`Blog`アプリの更新ハンドラーがサイトを再生成します。

Razorは通常の式出力をHTMLエスケープします。Markdownから生成した信頼できるHTMLを挿入する場合は
`@Html.Raw(Model.post.contentHtml)`のようにします。`Html.Raw`
へユーザー入力を未検証で渡すとXSSにつながるため注意してください。テンプレートはC#コードとして実行され、サンドボックス化されません。信頼できるテーマのみを使用してください。

### テンプレートモデル

全ページで`site`と`page`を利用できます。また`page`の項目はトップレベルにもコピーされるため、`page.title`と`title`
のどちらでも参照できます。

- `Model.site`: 設定項目と派生値。`InputPath`、`OutputPath`、`ThemePath`、`ThemeInputPath`、`Host`、`LinksUseHttps`、`BaseUrl`、
  `SiteTitle`、`Description`、`Copyright`、ページ件数、フィード設定、日付設定、`PreviewPort`など。
- `Model.page`: `title`、`pageTitle`（`SiteTitle - title`）、`route`、`canonicalUrl`、`socialImageUrl`、`description`、`ogType`、
  `isArticle`、`kind`、`pageNumber`、`totalPages`。
- `Model.content`: ページテンプレート描画後のHTML。共通レイアウト内では`@Html.Raw(Model.content)`のように出力します。

共通headはページのcanonical URL、description、Open Graph、Twitter Cardのメタデータと、現在のテーマ資産に合わせたContent
Security Policyを出力します。記事ページは`article`型となり、公開日・更新日・タグも追加されます。ソーシャル画像はテーマ入力の
`assets/images/icon.webp`を使い、記事の`Lead`があれば説明文に、なければ本文最初の段落をプレーンテキスト化して使います。CSPのmeta指定では
`frame-ancestors`など適用できないディレクティブがあるため、必要な場合はホスティング側のHTTPレスポンスヘッダーにも設定してください。

ページごとに追加される主な値:

| ページ       | 追加モデル                                                    |
|--------------|---------------------------------------------------------------|
| `index.html` | `posts`、`tags`、`pagination`                                 |
| `post.html`  | `post`、`tags`                                                |
| `posts.html` | 年ごとの`years`（各要素は`year`と`posts`）、全`posts`、`tags` |
| `tags.html`  | `tags`                                                        |
| `tag.html`   | `tag`、該当する`posts`、全`tags`、`pagination`                |

`post`と`posts`内の各記事は、`title`、`slug`、`route`、`published`、`publishedDisplay`、`updated`、`updatedDisplay`、`year`、
`contentHtml`、`excerptHtml`、`leadHtml`、`hasTags`、`tags`を持ちます。`excerptHtml`は本文の最初の段落です。日付の`published`／
`updated`はISO形式、`*Display`は`DateFormat`と`DateTimeDisplayCulture`に基づく表示です。タグは`name`、`slug`、`route`を持ちます。
`pagination`は`pageNumber`、`totalPages`、`hasNewer`、`newerUrl`、`hasOlder`、`olderUrl`を持ちます。

追加の設定キーも`Model.site.<キー>`としてテンプレートモデルに含まれます。`Site`セクション内に文字列、配列、ネストした値を追加してテーマ用に利用できます。

## 生成されるファイル

- `/`および`/page/{n}/`: 公開日降順の記事一覧。1ページ目以外はページ送り用のHTMLも生成します。
- `/posts/{slug}/`: 記事ページ。
- `/posts/`: 公開年別の記事一覧。
- `/tags/`: タグ一覧。
- `/tags/{tag}/`および`/tags/{tag}/{n}/`: タグ別記事一覧とページ送り。
- `feed.rss`、`feed.atom`: 対応する設定が`true`の場合に生成。
- `sitemap.xml`: 常に生成。

テンプレートで生成したHTMLは各ルートの`index.html`として配置します。`posts.html`、`tags.html`、タグページの`.html`
形式のエイリアスも生成されます。

## ライブラリからの利用

`Blog.Generator`を参照するアプリケーションでは、設定を読み込んで生成器を呼び出せます。

```csharp
using Blog.Generator;

var settings = SiteSettings.Load("settings.json");
await new SiteGenerator(typeof(Program).Assembly).GenerateAsync(settings);
```

プレビュー配信は`Blog.Generator.Preview.PreviewServer`がASP.NET Coreの`WebApplication`
と静的ファイルミドルウェアを使って行います。トップおよびディレクトリの`index.html`、拡張子なしの`.html`ルートにも対応します。通常は
ホストアプリケーションのCLIを利用してください。
