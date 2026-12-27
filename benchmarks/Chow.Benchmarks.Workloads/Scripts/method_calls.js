// Assigned to a var so the script can run more than once in the same globals:
// a class declaration can't be repeated.
var Account = class {
    constructor(balance) {
        this.balance = balance;
    }

    deposit(amount) {
        this.balance = this.balance + amount;
        return this.balance;
    }
};

function run() {
    const account = new Account(10);
    let t = 0;
    for (let i = 0; i < 50000; i++) {
        t = (t + account.deposit(i % 5)) % 1000003;
    }
    return t;
}

var result = run();
