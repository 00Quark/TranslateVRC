# TranslateVRC

Ferramenta de Editor para Unity que traduz automaticamente os menus de avatares VRChat.

## O que faz

Você arrasta o root do seu avatar, a ferramenta encontra todos os `VRCExpressionsMenu` linkados a ele, extrai todas as labels, traduz para os idiomas selecionados e salva assets separados por idioma — prontos para usar.

## Como usar

1. Abra **Tools → TranslateVRC** no Unity
2. Arraste o root do seu avatar no campo "Avatar Root"
3. A ferramenta lista todos os menus encontrados automaticamente
4. Selecione os idiomas alvo (PT-BR, EN, ES, JA já incluídos)
5. Configure a API de tradução na aba "API"
6. Clique **Traduzir e Salvar** — os menus traduzidos são salvos como novos assets

## Idiomas incluídos

| Código  | Nome                |
|---------|---------------------|
| pt-BR   | Português (Brasil)  |
| en      | English             |
| es      | Español             |
| ja      | 日本語              |

## Estrutura de pastas

```
TranslateVRC/
├── Editor/
│   ├── TranslateVRCWindow.cs       ← Janela principal
│   ├── AvatarMenuScanner.cs        ← Varre VRCExpressionsMenu do avatar
│   └── MenuAssetWriter.cs          ← Clona e escreve os menus traduzidos
├── Data/
│   └── TranslateVRCSettings.cs     ← ScriptableObject de configurações
├── Localization/
│   ├── pt-BR.json                  ← Cache de traduções PT-BR
│   ├── en.json                     ← Cache EN
│   ├── es.json                     ← Cache ES
│   └── ja.json                     ← Cache JA
└── README.md
```

## Estrutura do JSON de cache

```json
{
  "language": "pt-BR",
  "displayName": "Português (Brasil)",
  "cache": {
    "Expressions": "Expressões",
    "Toggle Hat": "Alternar Chapéu",
    "Fly": "Voar"
  }
}
```
O cache evita re-traduzir strings já conhecidas e economiza chamadas de API.

## Requisitos

- Unity 2022.3 LTS (versão usada pelo VRChat SDK3)
- VRChat SDK3 (com `VRCExpressionsMenu` e `VRCExpressionParameters`)
- **Não requer** UdonSharp nem nenhum componente de runtime — é 100% Editor

## APIs de tradução suportadas

- **LibreTranslate** (gratuito / self-hosted): https://libretranslate.com  
- **DeepL** (freemium, 500k chars/mês grátis): https://www.deepl.com/api
