// The tips (spec 2026-12-26-tips-design §1) with StoreKit 2. The game (Shop.cs) calls these C functions and asks for the state each frame.
// What has been given is always Apple's word (currentEntitlements, which works offline too): the game keeps no record of it.
import Foundation
import StoreKit

private let tips = ["fi.inetor.nomansforest.tip.small", "fi.inetor.nomansforest.tip.medium", "fi.inetor.nomansforest.tip.large"]

/// The same values as ShopState in SupportText.cs.
private enum State: Int32 { case asking, ready, unavailable, working, waitingForLeave, failed, nothingBought }

private final class Shop: @unchecked Sendable {
    static let shared = Shop()
    private let lock = NSLock()
    private var _state = State.asking, _given: Int32 = 0, products: [String: Product] = [:], started = false

    private func locked<T>(_ body: () -> T) -> T { lock.lock(); defer { lock.unlock() }; return body() }
    var state: State { get { locked { _state } } set { locked { _state = newValue } } }
    var given: Int32 { locked { _given } }
    func price(_ tip: Int) -> String { locked { tips.indices.contains(tip) ? products[tips[tip]]?.displayPrice ?? "" : "" } }

    func start() {
        if locked({ let was = started; started = true; return was }) { return }
        // What was bought elsewhere, a parent's leave and refunds come this way.
        Task.detached { for await update in Transaction.updates { if case .verified(let bought) = update { await bought.finish() }; await self.check() } }
        Task.detached { await self.check(); await self.ask() }
    }

    private func check() async {
        var bits: Int32 = 0
        for await entitlement in Transaction.currentEntitlements {
            if case .verified(let bought) = entitlement, bought.revocationDate == nil, let tip = tips.firstIndex(of: bought.productID) { bits |= 1 << Int32(tip) }
        }
        let result = bits
        locked { _given = result }
    }

    private func ask() async {
        let found = (try? await Product.products(for: tips)) ?? []
        locked {
            products = Dictionary(found.map { ($0.id, $0) }, uniquingKeysWith: { first, _ in first })
            _state = found.isEmpty ? .unavailable : .ready
        }
    }

    /// The page was opened: the prices again, if they did not come at the start.
    func askAgain() {
        guard locked({ if _state != .unavailable { return false }; _state = .asking; return true }) else { return }
        Task.detached { await self.ask() }
    }

    func buy(_ tip: Int) {
        guard tips.indices.contains(tip), let product = locked({ products[tips[tip]] }), begin() else { return }
        Task.detached {
            do {
                switch try await product.purchase() {
                case .success(.verified(let bought)): await bought.finish(); await self.check(); self.state = .ready
                case .success(.unverified): self.state = .failed
                case .pending: self.state = .waitingForLeave
                default: self.state = .ready // the player changed their mind
                }
            } catch { self.state = .failed }
        }
    }

    func restore() {
        guard begin() else { return }
        Task.detached {
            do { try await AppStore.sync(); await self.check(); self.state = self.given != 0 ? .ready : .nothingBought }
            catch StoreKitError.userCancelled { self.state = .ready }
            catch { self.state = .failed }
        }
    }

    private func begin() -> Bool { locked { if _state == .working { return false }; _state = .working; return true } }
}

@_cdecl("nmf_shop_start") public func nmfShopStart() { Shop.shared.start() }
@_cdecl("nmf_shop_ask") public func nmfShopAsk() { Shop.shared.askAgain() }
@_cdecl("nmf_shop_state") public func nmfShopState() -> Int32 { Shop.shared.state.rawValue }
/// A bit for each tip given.
@_cdecl("nmf_shop_given") public func nmfShopGiven() -> Int32 { Shop.shared.given }
@_cdecl("nmf_shop_buy") public func nmfShopBuy(_ tip: Int32) { Shop.shared.buy(Int(tip)) }
@_cdecl("nmf_shop_restore") public func nmfShopRestore() { Shop.shared.restore() }
/// The price as the store writes it, "1,99 €" (UTF-8, ends in a zero); empty when it is not known.
@_cdecl("nmf_shop_price") public func nmfShopPrice(_ tip: Int32, _ out: UnsafeMutablePointer<CChar>, _ size: Int32) { _ = strlcpy(out, Shop.shared.price(Int(tip)), Int(size)) }
