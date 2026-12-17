# Carbon Factors API

[![CI](https://github.com/wnmsoso9633-gif/carbon-factors-api/actions/workflows/ci.yml/badge.svg)](https://github.com/wnmsoso9633-gif/carbon-factors-api/actions/workflows/ci.yml)

IPCC 2006 기본 배출계수와 GWP(AR4·AR5·AR6)를 조회하고, 연료 사용량으로 고정연소 온실가스 배출량을 계산하는 **.NET 9 Minimal API** 입니다.
모든 산정 결과에 **계산 과정(trace)** 을 함께 돌려주어, 숫자가 어떻게 나왔는지 바로 검증할 수 있습니다.

- API 문서: 실행 후 `http://localhost:8080/docs` (Scalar) · OpenAPI `GET /openapi/v1.json`
- 문서 미리보기: <https://wnmsoso9633-gif.github.io/dev-han.github.io/demos/factor-api.html>

## 빠른 시작

```powershell
docker build -t carbon-factors-api .
docker run --rm -p 8080:8080 carbon-factors-api
```

```powershell
curl -X POST http://localhost:8080/api/v1/calculate/combustion `
  -H "Content-Type: application/json" `
  -d '{"fuel":"gas-diesel-oil","amount":1000,"unit":"t","gwp":"AR6"}'
```

```jsonc
{
  "fuel": "gas-diesel-oil", "gwpSet": "AR6", "energyTj": 43.0,
  "gases": [
    { "gas": "CO2", "emissionFactorKgPerTj": 74100, "kg": 3186300.0, "gwp": 1,    "co2eKg": 3186300.0 },
    { "gas": "CH4", "emissionFactorKgPerTj": 3,     "kg": 129.0,     "gwp": 29.8, "co2eKg": 3844.20 },
    { "gas": "N2O", "emissionFactorKgPerTj": 0.6,   "kg": 25.80,     "gwp": 273,  "co2eKg": 7043.40 }
  ],
  "totalCo2eTonnes": 3197.1876,
  "trace": [
    "energy = 1000 t = 1 Gg × NCV 43.0 TJ/Gg = 43.0 TJ",
    "CO2 = 43.0 TJ × 74100 kg/TJ = 3186300.0 kg → × GWP 1 = 3186300.0 kg CO2e",
    "CH4 = 43.0 TJ × 3 kg/TJ = 129.0 kg → × GWP 29.8 = 3844.20 kg CO2e",
    "N2O = 43.0 TJ × 0.6 kg/TJ = 25.80 kg → × GWP 273 = 7043.40 kg CO2e",
    "total = 3197187.60 kg CO2e = 3197.1876 t CO2e (AR6)"
  ]
}
```

## 엔드포인트

| Method | Path | 설명 |
|---|---|---|
| GET | `/api/v1/meta` | 데이터셋 버전·출처·지원 단위 |
| GET | `/api/v1/fuels?q=&category=` | 연료 검색 — 코드·영문·한글명 부분 일치 (`q=경유`), 카테고리 필터 |
| GET | `/api/v1/fuels/{code}` | 연료 1종의 NCV(TJ/Gg)와 CO2·CH4·N2O 배출계수(kg/TJ) |
| GET | `/api/v1/gwp/{set}` | GWP 세트 (AR4·AR5·AR6) — CH4, N2O, HFC-32·125·134a, R-410A, SF6, NF3 |
| GET | `/api/v1/units/convert?value=&from=&to=` | 질량(g·kg·t·Gg·lb) / 에너지(MJ·GJ·TJ·kWh·MWh·GWh·Gcal·toe·MMBtu) 변환 |
| POST | `/api/v1/calculate/combustion` | 고정연소 배출량 산정 (질량 또는 에너지 단위 입력) |
| POST | `/api/v1/calculate/combustion/batch` | 최대 100건 일괄 산정 + 합계 |
| GET | `/health` | 상태 확인 |

## 산정식 (IPCC 2006 Tier 1)

```
에너지(TJ) = 연료량(Gg) × NCV(TJ/Gg)          ← 에너지 단위로 넣으면 바로 TJ 로 변환
기체별 배출(kg) = 에너지(TJ) × 배출계수(kg/TJ)
CO2e(kg) = Σ 기체별 배출 × GWP                 ← 바이오매스 CO2 는 별도 보고, 합계에서 제외
```

## 설계

```
src/CarbonFactors.Core   순수 도메인 — 계수 카탈로그(내장 JSON), 단위 변환, 산정기 (프레임워크 의존 없음)
src/CarbonFactors.Api    Minimal API — 라우팅, ProblemDetails, OpenAPI + Scalar, 출력 캐시, 속도 제한, CORS
tests/CarbonFactors.Tests xUnit — 손계산 골든 값, 데이터 무결성, WebApplicationFactory 통합 시험
```

- **재현 가능한 산정**: 산정기는 순수 함수이고 계수는 불변 데이터. 같은 입력이면 언제나 같은 결과와 같은 trace.
- **정밀도**: 모든 계산을 `decimal` 로 수행해 부동소수 오차 없음 (결과는 소수 6자리 반올림).
- **오류 응답 표준화**: 잘못된 연료·단위·GWP 세트, 음수, 깨진 JSON → RFC 7807 `application/problem+json`.
- **운영 보호**: IP 당 분당 120회(산정 60회) 속도 제한, 조회 응답 10분 출력 캐시, 포트폴리오 출처만 허용하는 CORS.
- **데이터 검증**: 로드 시 중복 코드·비정상 계수를 거부하고, 테스트가 GWP 값과 R-410A 혼합 비율(HFC-32 : HFC-125 = 50 : 50)까지 확인.

## 테스트

```powershell
dotnet test   # 42건: 산정 골든 값, 단위 변환, 데이터 무결성, API 통합(ProblemDetails·CORS·배치·OpenAPI)
```

GitHub Actions 가 푸시마다 빌드(경고를 오류로) → 테스트 → Docker 이미지 빌드 → 컨테이너 스모크 테스트를 돌립니다.

## 데이터 출처

- 2006 IPCC Guidelines for National Greenhouse Gas Inventories, Vol. 2 Energy — Table 1.2 (NCV), Table 1.4 (CO2), Table 2.2 (CH4·N2O, energy industries)
- IPCC AR4 / AR5 / AR6 WG1 — 100년 GWP

> 기본값(Tier 1)은 국가 고유 계수가 없을 때 쓰는 값입니다. 실제 보고에는 국가·사업장 고유 계수를 우선 적용하세요.

## License

MIT
