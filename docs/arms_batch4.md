# 팔 4차 배치 (6종)

2026-12-07, nagis가 후보 12종 중 추천 6종을 골랐다. 그림(접합, 아이콘, 카드 그림)은 끝났고,
팔 효과는 아직 구현되지 않았다: 아래 "구현 지시"대로 Antigravity가 한다. 수치는 nagis가 확정했지만 플레이해 본
적은 없다.

## 왜 이 여섯인가

지금 팔 16종은 대부분 숫자를 더한다. 동료와 재고, 배리어, 고철을 건드리는 팔이 하나도 없어서 그 축을 채운다.

| 팔 | 어깨 | 희귀도 | 기증 몬스터 | 효과 | 축 |
| --- | --- | --- | --- | --- | --- |
| 엄니 Tusk | 도끼 | 고급 | 추적 습격자 (멧돼지) | 동료가 살아있다면 동료도 대상에게 피해 2 | 동료 |
| 유령검 Ghost Blade | 도끼 | 희귀 | 유령 기사 | 타격이 방어도를 무시 | 관통 |
| 습격자 도끼 Raider Axe | 도끼 | 일반 | 도끼 습격자 | 처음 사용 시 추가 피해 8 | 농담 |
| 산 방패 Living Shield | 망치 | 고급 | 살아있는 방패 | 재고 2 | 동료 |
| 큐브 Cube | 망치 | 고급 | 큐브형 구조체 | 배리어 수치를 2 높임 | 배리어 |
| 압축 Crusher | 망치 | 고급 | 분쇄자 (카이저 크랩의 집게발) | 처음 사용 시 손에 고철 1장 | 고철 |

이름은 가칭이다. "방패 팔"(막아봇)이 이미 있어서 살아있는 방패 쪽은 "산 방패"로 적었다.

## 효과 세부

팔 효과는 타격 태그가 붙은 모든 카드(도끼 팔) 또는 수비 태그가 붙은 모든 카드(망치 팔)에 붙는다: 기본 타격·수비
4장씩만이 아니라 협공 타격, 회전 타격, 엄호 수비 같은 카드도 포함이다. 2026-12-07의 하향(전극 4→3 등)에 맞춰 낮게 잡았다.

- **엄니**: 협공 타격과 같은 동료 공격이다 (`StockCmd.BuddyAttack`). 쉐도우 프로토콜("타격을 사용할 때마다
  동료도 대상에게 피해 5")의 약한 상시판이라 둘은 겹쳐 쌓인다. 강철 연대(동료 공격 피해 +4)가 있으면 타격마다
  6이 된다: 이 조합이 과한지 봐야 한다.
- **유령검**: 드릴 돌파의 "방어도를 무시하고"와 같은 처리다 (`Cards/Rare/DrillBreakCard.cs`).
- **도끼**: 도끼를 떼고 도끼를 단다는 농담이다. 바닐라 인챈트 활기(`VIGOROUS`)의 관례를 따른다. 바닐라의
  "처음 사용 시"는 카드마다 따로 세므로, 덱의 타격 카드마다 전투당 한 번씩 발동한다(기본 타격 4장만이면 최대 +32).
- **산 방패**: 엄호 수비의 재고와 같다 (`StockCmd.Stock`). 기본 수비 4장만이면 한 바퀴에 재고 8이다.
- **큐브**: 배리어는 쌓이는 수치가 아니라 문턱값이다(그 수치 이하의 공격을 무시, 넘으면 파괴). 그래서
  `BarrierCmd.Apply(2)`는 쓸모가 없다: 더 큰 배리어가 있으면 아무 일도 없고, 없으면 2짜리가 생긴다.
  `BarrierCmd.Raise(2)`를 쓴다: 있으면 수치 +2, 없으면 2짜리를 만든다.
- **압축**: 고철은 구현돼 있다(`Cards/Token/Scrap.cs`). 고철은 0코에 손해가 없어 "사용할 때마다"는
  과하므로 처음 사용 시로 묶었다. 바닐라 인챈트 신속(`SWIFT`)의 관례다. 덱의 수비 카드마다 전투당 한 번씩
  (기본 수비 4장만이면 최대 고철 4장).
- **양팔 공명**(타격에 망치 팔 효과, 수비에 도끼 팔 효과도 발동)의 가치가 재고와 배리어 팔로 크게 오른다.

## 문구

공식 문구는 Spire Codex(`spire-codex` 스킬)에서 확인했다.

### 기증 몬스터의 공식 이름

카드 설명("추적 습격자의 엄니를 단 팔.")에 쓴다.

| ID | kor | eng | jpn | zhs |
| --- | --- | --- | --- | --- |
| `TRACKER_RUBY_RAIDER` | 추적 습격자 | Tracker Raider | トラッカーレイダー | 劫掠者追踪手 |
| `SPECTRAL_KNIGHT` | 유령 기사 | Spectral Knight | スペクトルナイト | 幽灵骑士 |
| `AXE_RUBY_RAIDER` | 도끼 습격자 | Axe Raider | アックスレイダー | 劫掠者斧手 |
| `LIVING_SHIELD` | 살아있는 방패 | Living Shield | リビングシールド | 活体盾 |
| `CUBEX_CONSTRUCT` | 큐브형 구조체 | Cubex Construct | キューベックス | 方柱构装体 |
| `CRUSHER` | 분쇄자 | Crusher | クラッシャー | 碾碎爪 |

### "처음 사용 시"의 공식 문구 (도끼, 압축)

| 언어 | 활기 `VIGOROUS` |
| --- | --- |
| kor | 이 카드를 처음 사용 시, 추가로 피해를 [blue]{Amount}[/blue] 줍니다. |
| eng | The first time this card is played, it deals [blue]{Amount}[/blue] additional damage. |
| jpn | 各戦闘で初めてプレイした時、[blue]{Amount}[/blue]の追加ダメージを与える。 |
| zhs | 第一次打出这张牌时，造成[blue]{Amount}[/blue]点额外伤害。 |

### 한국어 문구 안

`enchantments.json`의 `description`(숫자에 `[blue]`)과 `extraCardText`(숫자에 색 없음) 두 가지가 필요하다.
다른 언어는 이 모드의 기존 문구를 본으로 삼는다: 동료 공격은 협공 타격, 재고는 엄호 수비, 배리어 수치는 절대 방벽.

| 팔 | description |
| --- | --- |
| 엄니 팔 | 동료가 살아있다면 동료도 대상에게 피해를 [blue]2[/blue] 줍니다. |
| 유령검 팔 | [gold]방어도[/gold]를 무시합니다. |
| 습격자 도끼 팔 | 이 카드를 처음 사용 시, 추가로 피해를 [blue]8[/blue] 줍니다. |
| 산 방패 팔 | [gold]재고[/gold] [blue]2[/blue]. |
| 큐브 팔 | [gold]배리어[/gold] [blue]2[/blue].\n이미 [gold]배리어[/gold]가 있다면 대신 수치를 [blue]2[/blue] 높입니다. |
| 압축 팔 | 이 카드를 처음 사용 시, [gold]손[/gold]에 [gold]고철[/gold]을 [blue]1[/blue]장 추가합니다. |

## 기증 조각

게임을 푼 폴더의 `animations/monsters/<폴더>`에서 그림 조각 이름을 확인했다. 슬롯과 본 이름은 확인하지 않았다:
`AxebotRig.Graft`(`Workshop/View/WorkshopModel.cs`의 `WorkshopGrafts`)에는 슬롯 이름과 기준 본이 들어가므로
리그를 열어 봐야 한다.

| 팔 | 폴더 | 리그 파일 | 쓸 조각 | 걱정 |
| --- | --- | --- | --- | --- |
| 엄니 | `tracker_ruby_raider` | `ruby_raider_tracker.skel`, `tracker_ruby_raider.tres` | `boar_back/boar_tusk` | 엄니만은 20x31로 아주 작다. `boar_back/boar_head`(103x92)를 통째로 다는 쪽이 나을 수 있다 |
| 유령검 | `spectral_knight` | `spectral_knight.skel`, `spectral_knight_skel_data.tres` | `sword` (`sword shadow`, `extra sword hand`도 있음) | 없음 |
| 도끼 | `axe_ruby_raider` | `axe_ruby_raider.skel`, `axe_ruby_raider_skel_data.tres` | `axe` (138x206) | 잘라봇의 도끼와 달라 보여야 농담이 된다 |
| 산 방패 | `living_shield` | `living_shield.skel`, `living_shield_skel_data.tres` | `shield`, `shield bottom` | 몸통(`bod`)까지 달지는 봐야 안다 |
| 큐브 | `cubex_construct` | `cubex_construct.skel`, `cubex_construct_skel_data.tres` | `moss1/top`, `moss1/bottom`, `orb`, 눈 | 이끼 스킨이 셋(`moss1`~`moss3`)이라 스킨을 골라야 한다 |
| 압축 | `kaiser_crab` | `kaiser_crab.skel`, `kaiser_crab_skeleton_data.tres` | `arm_l_top`, `claw_l_2`, `claw_l_1` (왼쪽 집게발 = 분쇄자) | 없음. 처음에는 압축벌레를 통째로 달았는데 nagis가 "벌레 팔은 좀 그렇다"고 해서 2026-12-07에 바꿨다 |

### 달아 본 결과 (2026-12-07)

여섯 조각을 `WorkshopGrafts`("The fourth batch")에 넣고 `run.ps1 arms`로 렌더했다. 아이콘과 임시 카드 그림은
`python art/tools/make_icons.py arms4`가 만든다. 보드는 `art/render/arms/batch4_look.png`(카드와 아이콘),
`batch4_worn.png`(잘라봇이 단 모습). 게임 안에서는 보지 않았다.

- 엄니: 엄니만은 너무 작아 멧돼지 머리를 통째로 달았다(귀, 머리, 엄니, 눈). 뒤집히지 않게 좌우 반전(`Flip`).
- 큐브: 블록과 눈이 스킨의 그림이라 `moss1`과 `circleeye`를 합쳐 입힌다(`Skins`).
- 산 방패: 방패 두 조각만. 몸통은 달지 않았다.
- 한 번 다시 앉혔다(nagis: "엉성하게 달린 게 있다"): 조각마다 팔뚝 끝에서 시작하게 옮겼다. 남은 흠은 유령검뿐이다: 자루가 원래 투명하게 흐려지는 그림이라, 자루 끝이 팔뚝 위에 따로 떨어져 보인다.
- 카드 그림은 채색본이다(2026-12-07, `runware_cards.py`의 `parts5`와 `parts6` 세트, GPT Image 시트 두 장에 $0.18).
  `parts5`는 엄니·유령검·도끼·산 방패 네 장을 그대로 넣었다. `parts6`은 큐브와 압축을 두 안씩 그렸고,
  큐브는 3번(눈싸움), 압축은 2번(호두 까기)을 넣었다. 1번과 4번은 도끼를 손으로 쥐고 있어서 뺐다.
  그러니 `make_icons.py arms4`를 다시 돌리면 채색본 위에 임시 그림이 덮인다: 아이콘만 필요하면 조심할 것.
- 아이콘과 카드 그림의 파일 이름은 클래스 이름을 가정했다(`ghostbladearmpart`, `ghost_blade_arm_part_card` 등; 압축 팔은 `crusherarmpart`, `crusher_arm_part_card`).

## 구현 지시 (Antigravity용)

2026-12-07에 nagis가 효과와 수치를 위 표대로 확정했다. 그림은 끝났다: 접합(`WorkshopGrafts`의 "The fourth batch"),
아이콘(`SuperAxebot/images/enchantments/*armpart.png`), 카드 그림(`card_portraits`와 `big`), 프리뷰의 팔 목록은
이미 들어 있으니 건드리지 않는다. 남은 일은 팔 클래스, 카드 클래스, 문구, 양팔 공명 보정, README 표다.
`python art/tools/make_icons.py arms4`는 돌리지 말 것(채색본을 덮어쓴다).

### 클래스 이름 (그림 파일 이름이 여기에 묶여 있다)

아이콘은 `GetType().Name.ToLowerInvariant()`, 카드 그림은 카드 ID를 소문자로 바꾼 이름으로 찾는다. 아래 이름을
그대로 써야 이미 넣어 둔 그림이 붙는다.

| 팔 | 팔 클래스 (`Parts/`) | 카드 클래스 (`Cards/Parts/`) | 어깨 | 희귀도 | 접합 |
| --- | --- | --- | --- | --- | --- |
| 엄니 | `TuskArmPart` | `TuskArmPartCard` (`CardType.Attack`) | `PartSlot.Strike` | Uncommon | `WorkshopGrafts.BoarTusk` |
| 유령검 | `GhostBladeArmPart` | `GhostBladeArmPartCard` (`Attack`) | `Strike` | Rare | `GhostSword` |
| 도끼 | `AxeArmPart` | `AxeArmPartCard` (`Attack`) | `Strike` | Common | `RaiderAxe` |
| 산 방패 | `LivingShieldArmPart` | `LivingShieldArmPartCard` (`CardType.Skill`) | `PartSlot.Defend` | Uncommon | `LivingShield` |
| 큐브 | `CubeArmPart` | `CubeArmPartCard` (`Skill`) | `Defend` | Uncommon | `CubexCube` |
| 압축 | `CrusherArmPart` | `CrusherArmPartCard` (`Skill`) | `Defend` | Uncommon | `CrabClaw` |

카드 클래스는 `LanceArmPartCard.cs`처럼 한 줄이다. 팔은 `PartCard.All`이 `ModelDb`에서 스스로 찾으므로 등록할
목록은 따로 없다(개조, 무기 카드팩, 초고열 용광로가 모두 그 목록을 쓴다).

### 팔마다

본으로 삼을 파일: 추가 효과는 `CrossbowArmPart.cs`·`GripperArmPart.cs`(`OnPlay`와 `HasExtraCardText`), 피해 증가는
`SwordArmPart.cs`(`EnchantDamageAdditive`). 수치는 다른 팔처럼 `public const int`로 둔다.

1. **엄니** (`BuddyDamage = 2`). `OnPlay`에서 쉐도우 프로토콜(`Powers/ShadowProtocolPower.cs`)과 같은 순서로:
   `StockCmd.GetAliveBuddy(Card.Owner)`가 없으면 끝. 대상은 `cardPlay?.Target`이 살아 있으면 그것, 아니면
   `HittableEnemies`의 첫 적(회전 타격처럼 대상이 없는 타격). `StockCmd.BuddyAttack(choiceContext, buddy, target,
   BuddyDamage, Card, cardPlay)`. 강철 연대의 보너스는 `BuddyAttack` 안에서 더해지므로 따로 더하지 않는다.
   툴팁은 `StockCmd.HoverTip()`.
2. **유령검**. 인챈트에는 피해의 속성(`ValueProp`)을 바꾸는 훅이 없다. 타격 카드들은 `DamageCmd.Attack(...)`으로
   치고 그 속성은 `ValueProp.Move`로 고정이라, 카드마다 고칠 수도 없다. 그래서 Harmony 프리픽스 하나로 한다:
   `CreatureCmd.Damage(PlayerChoiceContext, IEnumerable<Creature>? targets, decimal amount, ValueProp props,
   Creature? dealer, CardModel? cardSource, CardPlay? cardPlay)`. 다른 `Damage` 오버로드와 `AttackCommand`가 모두
   이 하나로 모이고, 0.111과 0.114 양쪽에 같은 시그니처로 있다(오버로드가 많으니 인자 타입을 명시해 집을 것).
   프리픽스는 `ref ValueProp props`를 받아, `cardSource?.Enchantment is GhostBladeArmPart`이고
   `props.IsPoweredAttack()`이면 `props |= ValueProp.Unblockable`. 패치 본은
   `Companions/BuddyDamageHookPatch.cs`. 이 조건이면 다른 팔의 추가 피해(Unpowered)와 동료 공격(`cardSource`
   없음)은 그대로 방어도에 막힌다: 의도한 동작이다. `HasExtraCardText`는 켠다(카드에 "방어도를 무시합니다."가
   보여야 한다). 툴팁은 `StaticHoverTip.Block`.
3. **도끼** (`Bonus = 8`). 바닐라 `Vigorous`와 똑같이: `EnchantDamageAdditive`는
   `Status == EnchantmentStatus.Normal && props.IsPoweredAttack()`일 때만 `Bonus`, `AfterCardPlayed`에서
   `cardPlay.Card == Card`이면 `Status = EnchantmentStatus.Disabled`. 바닐라처럼 다단 타격은 그 한 번의 사용 안에서
   매 타격에 붙는다. `ShowAmount`는 쓰지 않는다(이 모드의 팔은 수치를 상수로 둔다).
4. **산 방패** (`StockAmount = 2`). `OnPlay`에서 `StockCmd.Stock(choiceContext, Card.Owner, StockAmount, Card)`.
   툴팁은 `StockCmd.HoverTip()`.
5. **큐브** (`Boost = 2`). `OnPlay`에서 `BarrierCmd.Raise(choiceContext, Card.Owner.Creature, Boost,
   Card.Owner.Creature, Card)`: 배리어가 있으면 수치 +2, 없으면 2짜리를 만든다. `Apply`를 쓰면 안 된다(위 "효과
   세부"). 툴팁은 `HoverTipFactory.FromPower<BarrierPower>()`.
6. **압축**. 바닐라 `Swift`와 똑같이: `OnPlay`에서 `Status == Normal`일 때만 `Status = Disabled`로 바꾸고 고철 1장을
   손에 넣는다. 고철을 손에 넣는 줄은 `Cards/Rare/BuddyDetonate.cs`에 있다:
   `CardPileCmd.AddGeneratedCardToCombat(combatState.CreateCard<Scrap>(owner), PileType.Hand, owner)`
   (`combatState`는 `Card.Owner.Creature.CombatState`, 없으면 끝). 툴팁은 `HoverTipFactory.FromCard<Scrap>()`.

### 양팔 공명 보정 (빠뜨리면 버그)

양팔 공명(`Powers/DualResonancePower.cs`)은 반대쪽 팔을 매번 새로 복제해(`extraArm.ToMutable()`) `OnPlay`를 부른다.
복제본의 `Status`는 늘 `Normal`이라, 그대로 두면 "처음 사용 시" 두 팔이 공명으로는 매번 발동한다(타격을 쓸 때마다
고철 1장). 공명 쪽에서 카드마다 한 번으로 막는다:

- `AxebotPart`에 `public virtual bool OncePerCard => false;`를 두고 도끼와 압축만 `true`.
- `DualResonancePower`에 `HashSet<(CardModel, ModelId)>` 필드(파워는 전투 하나만 살므로 전투마다 저절로 비워진다).
  `AfterCardPlayed`에서 `extraArm.OncePerCard`이면 `(cardPlay.Card, extraArm.Id)`를 넣어 보고, 이미 있으면 `OnPlay`를
  부르지 않는다.
- 같은 파워의 `ModifyDamageAdditive`는 수비 태그 카드가 피해를 줄 때 도끼 팔의 `EnchantDamageAdditive`를 부른다
  (도킹된 원본이라 역시 늘 `Normal`). `OncePerCard`이고 그 짝이 이미 집합에 있으면 0을 돌려준다. 집합에 넣는 것은
  `AfterCardPlayed`에서만 한다(피해 미리보기가 집합을 건드리면 안 된다).
- 타격·수비 태그가 둘 다 붙은 카드는 공명이 건드리지 않는다(`PartInstaller.IsDualTagged`): 그대로 둔다.

### 문구

키는 `enchantments.json`의 `SUPERAXEBOT-<NAME>_ARM_PART.title` / `.description` / `.extraCardText`와 `cards.json`의
`SUPERAXEBOT-<NAME>_ARM_PART_CARD.title` / `.description`이다(`<NAME>`: `TUSK`, `GHOST_BLADE`, `AXE`, `LIVING_SHIELD`,
`CUBE`, `CRUSHER`). `extraCardText`는 `description`에서 숫자의 `[blue]` 태그만 뺀 것이다. 도끼 팔은
`EnchantDamageAdditive`만 쓰므로 `extraCardText`가 없다(칼날 팔과 같다).

이름(가칭):

| | kor | eng | jpn | zhs |
| --- | --- | --- | --- | --- |
| 엄니 | 엄니 팔 | Tusk Arm | タスクアーム | 獠牙臂 |
| 유령검 | 유령검 팔 | Ghost Blade Arm | ゴーストブレードアーム | 幽灵剑臂 |
| 도끼 | 습격자 도끼 팔 | Raider Axe Arm | レイダーアックスアーム | 劫掠者斧臂 |
| 산 방패 | 산 방패 팔 | Living Shield Arm | リビングシールドアーム | 活体盾臂 |
| 큐브 | 큐브 팔 | Cube Arm | キューブアーム | 方柱臂 |
| 압축 | 압축 팔 | Crusher Arm | クラッシャーアーム | 碾碎爪臂 |

도끼만 "도끼 팔"로 하면 개조 화면의 어깨 이름("도끼 팔", "망치 팔")과 겹쳐서, nagis가 2026-12-07에 "습격자 도끼 팔"로
정했다. 나머지 다섯 이름은 가칭 그대로다.

`enchantments.json`의 `description`:

| | kor | eng | jpn | zhs |
| --- | --- | --- | --- | --- |
| 엄니 | 동료가 살아있다면 동료도 대상에게 피해를 [blue]2[/blue] 줍니다. | If your companion is alive, it also deals [blue]2[/blue] damage to the target. | 相棒が生存中なら、相棒も対象に[blue]2[/blue]ダメージを与える。 | 若同伴存活，同伴也对目标造成 [blue]2[/blue] 点伤害。 |
| 유령검 | [gold]방어도[/gold]를 무시합니다. | Ignores [gold]Block[/gold]. | [gold]ブロック[/gold]を無視する。 | 无视[gold]格挡[/gold]。 |
| 도끼 | 이 카드를 처음 사용 시, 추가로 피해를 [blue]8[/blue] 줍니다. | The first time this card is played, it deals [blue]8[/blue] additional damage. | 各戦闘で初めてプレイした時、[blue]8[/blue]の追加ダメージを与える。 | 第一次打出这张牌时，造成[blue]8[/blue]点额外伤害。 |
| 산 방패 | [gold]재고[/gold] [blue]2[/blue]. | [gold]Stock[/gold] [blue]2[/blue]. | [gold]在庫[/gold][blue]2[/blue]。 | [gold]库存[/gold] [blue]2[/blue]。 |
| 큐브 | [gold]배리어[/gold] [blue]2[/blue].\n이미 [gold]배리어[/gold]가 있다면 대신 수치를 [blue]2[/blue] 높입니다. | [gold]Barrier[/gold] [blue]2[/blue].\nIf you already have a [gold]Barrier[/gold], raise its threshold by [blue]2[/blue] instead. | [gold]バリア[/gold][blue]2[/blue]。\nすでに[gold]バリア[/gold]がある場合、代わりに数値を[blue]2[/blue]増加させる。 | [gold]屏障[/gold] [blue]2[/blue]。\n如果你已拥有[gold]屏障[/gold]，改为使其数值提高[blue]2[/blue]。 |
| 압축 | 이 카드를 처음 사용 시, [gold]손[/gold]에 [gold]고철[/gold]을 [blue]1[/blue]장 추가합니다. | The first time this card is played, add [blue]1[/blue] [gold]Scrap[/gold] into your [gold]Hand[/gold]. | 各戦闘で初めてプレイした時、[gold]スクラップ[/gold]を[blue]1[/blue]枚[gold]手札[/gold]に加える。 | 第一次打出这张牌时，将[blue]1[/blue]张[gold]废铁[/gold]加入你的[gold]手牌[/gold]。 |

큐브의 문구가 두 줄인 것은 배리어가 없을 때 2짜리가 생기는 것까지 적어야 맞기 때문이다: 절대 방벽의 문구가 그 본이다. "처음 사용 시"는 바닐라 활기(`VIGOROUS`)의 공식 문구다.

`cards.json`의 `description`은 세 줄이다: 희귀도, 한 줄 소개, 적용 대상. 첫 줄과 셋째 줄은 같은 희귀도·같은 어깨의
기존 카드에서 그대로 가져온다(일반 `SWORD_ARM_PART_CARD`, 고급 `CROSSBOW_ARM_PART_CARD`, 희귀
`SPIKE_ARM_PART_CARD`; 수비 쪽 셋째 줄은 `GRIPPER_ARM_PART_CARD`). 둘째 줄:

| | kor | eng | jpn | zhs |
| --- | --- | --- | --- | --- |
| 엄니 | 추적 습격자의 멧돼지 머리를 단 팔. | An arm carrying the head of a Tracker Raider's boar. | トラッカーレイダーの猪の頭を付けた腕。 | 装有劫掠者追踪手野猪头的机械臂。 |
| 유령검 | 유령 기사의 검을 단 팔. | An arm carrying a Spectral Knight's sword. | スペクトルナイトの剣を付けた腕。 | 装有幽灵骑士之剑的机械臂。 |
| 도끼 | 도끼 습격자의 도끼를 단 팔. | An arm carrying an Axe Raider's axe. | アックスレイダーの斧を付けた腕。 | 装有劫掠者斧手斧头的机械臂。 |
| 산 방패 | 살아있는 방패의 방패를 단 팔. | An arm carrying a Living Shield's shield. | リビングシールドの盾を付けた腕。 | 装有活体盾盾牌的机械臂。 |
| 큐브 | 큐브형 구조체를 통째로 단 팔. | An arm carrying a whole Cubex Construct. | キューベックスをまるごと付けた腕。 | 装有整个方柱构装体的机械臂。 |
| 압축 | 분쇄자를 단 팔. | An arm carrying the Crusher. | クラッシャーを付けた腕。 | 装有碾碎爪的机械臂。 |

몬스터 이름은 위 "기증 몬스터의 공식 이름" 표의 것이다. 일본어·중국어 문장은 기존 팔 카드의 틀에 맞춰 내가 지은
것이라, 원어민 검수는 받지 않았다.

### 끝났다고 하기 전에

- `pwsh tools/build_install.ps1 -NoInstall`이 경고 0, 오류 0.
- README의 팔 표에 여섯 줄, 그리고 "A fourth batch of six is drawn but not in the game yet" 문장을 고친다.
- 게임에서 볼 것(콘솔 `axebot_partdraw <이름>`은 연출만 보여 주고 팔을 주지는 않으니, 개조나 무기 카드팩으로 얻는다):
  유령검 타격이 방어도 있는 적의 체력을 바로 깎는지, 도끼의 +8이 카드마다 전투당 한 번인지와 다음 전투에 돌아오는지,
  압축의 고철이 수비 카드마다 한 번인지, 양팔 공명을 켠 채로도 한 번인지, 큐브가 배리어 없을 때 2짜리를 만드는지.

## 팔 하나에 필요한 것 (README의 절차)

1. `SuperAxebotCode/Parts/<Name>ArmPart.cs` (예: `LanceArmPart.cs`, `GlobeArmPart.cs`).
2. `SuperAxebotCode/Cards/Parts/<Name>ArmPartCard.cs`: `PartCard<T>` 한 줄.
3. `WorkshopGrafts`에 조각 항목: 리그, 슬롯, 기준 본, 크기, 회전, 이동. 숫자는 `run.ps1 arms`로 보면서 맞춘다.
4. 기증 몬스터의 파일을 `tools/workshop_preview/animations/monsters`에 복사 (프리뷰용).
5. 네 언어의 `enchantments.json`과 `cards.json`. 카드 설명 첫 줄은 희귀도다.
6. 아이콘과 카드 그림. `art/tools/make_icons.py`에 배치를 추가해 임시 그림을 만들고, 카드 그림은
   `art/tools/runware_cards.py`의 `parts2`~`parts4` 세트처럼 새 세트를 만든다.
7. README의 팔 표.
