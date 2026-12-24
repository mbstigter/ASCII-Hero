const key = 'ascii-hero.save';

export function read() {
    return localStorage.getItem(key);
}

export function write(data) {
    localStorage.setItem(key, data);
}
