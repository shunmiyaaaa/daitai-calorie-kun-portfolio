# 大体カロリー計算くん

食事や運動の記録を続けやすくするために作った Web アプリです。「昼に鮭おにぎりを2個」「30分ウォーキング」のような文章や料理写真から、カロリーと栄養素を概算します。利用者が内容を確認してから保存でき、記録後は食品明細や運動内容を編集できます。推定値は日々の振り返りの目安です。

## 主な機能

- **AIによる概算と確認** — 文章や料理写真から、摂取・消費カロリーとPFC（たんぱく質・脂質・炭水化物）を推定。確認画面から記録します。
- **記録と振り返り** — 日別詳細と月間カレンダー、食事・運動記録の編集と削除、よく使う記録のお気に入り登録に対応します。
- **プロフィールと消費カロリー** — Mifflin–St Jeor式で基礎代謝（BMR）を求め、選択した生活レベルに応じて1日の消費カロリーの目安を表示します。
- **アカウントと運用** — メール確認、パスワード再設定、任意のGoogleログイン、認証アプリによる2段階認証に対応。管理画面でユーザーや利用上限を管理し、管理操作を監査ログに記録します。

## 技術スタックと構成

| 領域 | 使用技術 |
| --- | --- |
| Web・画面 | C# / .NET 8、ASP.NET Core Razor Pages、Bootstrap、JavaScript |
| 認証・データ | ASP.NET Core Identity、EF Core、Npgsql、PostgreSQL |
| 外部連携 | OpenAI Responses API（Structured Outputs）、Google OAuth、SMTP |
| 検証 | xUnit |

画面、認証、業務処理を一つのASP.NET Coreアプリで実行します。Razor PageのPageModelが入力を受け取り、用途別のサービスとEF Coreを呼び出します。

```mermaid
flowchart LR
    User["ブラウザ"] -->|HTTPS| CF["CloudFront / ACM"]
    CF --> EB["Elastic Beanstalk<br/>Nginx → Kestrel / Razor Pages"]
    EB -->|EF Core / Npgsql| DB["Amazon RDS for PostgreSQL"]
    EB --> AI["OpenAI Responses API"]
    EB --> Email["Amazon SES / SMTP"]
    EB --> Google["Google OAuth"]
```

運用時はCloudFrontとACMで利用者向けHTTPSを終端し、Elastic Beanstalk上でアプリを実行して非公開のRDSにデータを保存します。下記の手順でローカル起動する場合は .NET と PostgreSQL を使います。

## 設計とセキュリティ

| 設計上の工夫 | 実装 |
| --- | --- |
| AIの推定と確定記録を分離 | JSON Schemaで応答を構造化し、アプリ側でも検証します。結果は確定前データとして保持し、利用者の確認後に正式な記録へ反映します。 |
| データへのアクセスを利用者単位に制限 | 食事・運動・プロフィールの取得や更新をIdentityの `UserId` で絞ります。管理画面にはマスターロールと2段階認証が必要です。 |
| 利用上限を競合時にも適用 | AIのユーザー別・全体の日次上限と、確認済みアカウント数の上限をPostgreSQLのトランザクションとアドバイザリロックで管理します。 |
| 日付と集計の基準を統一 | 日付を日本時間の午前5時で区切ります。月間カレンダーは対象月の食事・運動を日別にDBで集計します。 |
| 画像と通信を検証 | 画像の形式・ファイルシグネチャ・容量を検証します。写真は概算リクエストに使用し、アプリのDBやファイル領域には保存しません。本番のRDS接続はCAとホスト名を検証します。 |

フォームにはRazor PagesのCSRF対策を使用し、CSPや認証画面のIP単位レート制限も適用します。推定に使う入力内容・料理写真・必要なプロフィール情報はOpenAI APIへ送信します。

## ディレクトリ

| パス | 内容 |
| --- | --- |
| `Pages/` | ダッシュボード、カレンダー、記録・管理画面とPageModel |
| `Areas/Identity/` | ログイン、登録、メール確認、パスワード再設定、2段階認証 |
| `Services/` | AI推定、利用制限、登録、BMR、日付境界、メール、監査 |
| `Data/`、`Models/`、`Migrations/` | EF Coreの設定、モデル、PostgreSQLマイグレーション |
| `wwwroot/` | CSS、JavaScript、アイコン、Web App Manifest |
| `tests/Calory.Tests/` | xUnitテスト。AIスキーマ、画像検証、集計・計算、認証に関するロジックを検証 |

## ローカルで起動する

.NET 8 SDK（対応バージョンは [global.json](global.json) を参照）とPostgreSQLが必要です。開発用の空のデータベースと、そこでマイグレーションを実行できるユーザーを用意します。リポジトリのルートで以下を実行してください。接続文字列はローカルの値へ置き換えます。

```sh
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=localhost;Port=5432;Database=calory;Username=calory_dev;Password=YOUR_LOCAL_PASSWORD" --project Calory.csproj
dotnet restore Calory.sln
dotnet run --project Calory.csproj --launch-profile http
```

起動時にEF Coreが未適用のマイグレーションを適用します。ブラウザで `http://localhost:5057` にアクセスすると、ログイン画面が表示されます。外部サービスは試す機能に応じて設定します。

| 試す機能 | 設定 |
| --- | --- |
| ローカルのログイン・ログイン後の画面 | 開発DB専用の初期ユーザーを `InitialAdmin:Email` と `InitialAdmin:Password` で起動時に作成できます。作成後は両方の設定を削除してください。管理画面を試す場合はログイン後に2段階認証を登録します。 |
| AI推定 | `OpenAI:ApiKey` をUser Secretsに設定するか、`OPENAI_API_KEY` を環境変数で渡します。必要に応じて `OpenAI:Model` を利用可能なモデルに変更します。 |
| 新規登録・パスワード再設定メール | SMTP接続を `Email:SmtpHost`、`Email:SmtpPort`、`Email:EnableSsl`、`Email:From` で設定します。SMTPサーバーが認証を要求する場合は `Email:Username` と `Email:Password` も設定します。 |
| Googleログイン | `Authentication:Google:ClientId` と `Authentication:Google:ClientSecret` を設定し、使用するURLの `/signin-google` をGoogle側で許可します。 |

```sh
dotnet build Calory.sln
dotnet test tests/Calory.Tests/Calory.Tests.csproj
```

マイグレーションを個別に実行する場合は `dotnet tool restore` の後に `dotnet ef database update` を使います。

## AI支援を使った開発

アプリの開発と公開前レビューにAI支援を利用しています。公開前レビューでは、ソースコードと構成を照合し、説明と実装の差を修正しました。変更は差分で確認でき、アプリのビルドと既存のxUnitテストで検証しています。
