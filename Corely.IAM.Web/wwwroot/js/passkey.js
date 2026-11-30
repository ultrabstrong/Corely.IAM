function toBytes(value) {
    const base64 = value.replace(/-/g, "+").replace(/_/g, "/");
    const padded = base64 + "===".slice((base64.length + 3) % 4);
    return Uint8Array.from(atob(padded), (c) => c.charCodeAt(0));
}

function toText(buffer) {
    let binary = "";
    for (const byte of new Uint8Array(buffer)) {
        binary += String.fromCharCode(byte);
    }
    return btoa(binary).replace(/\+/g, "-").replace(/\//g, "_").replace(/=+$/, "");
}

function withIds(descriptors) {
    return (descriptors || []).map((d) => ({ ...d, id: toBytes(d.id) }));
}

export function isSupported() {
    return typeof window.PublicKeyCredential === "function";
}

export async function create(optionsJson) {
    const options = JSON.parse(optionsJson);
    options.challenge = toBytes(options.challenge);
    options.user.id = toBytes(options.user.id);
    options.excludeCredentials = withIds(options.excludeCredentials);

    const credential = await navigator.credentials.create({ publicKey: options });
    const response = credential.response;
    return {
        credentialId: credential.id,
        publicKey: toText(response.getPublicKey()),
        algorithm: response.getPublicKeyAlgorithm(),
        authenticatorData: toText(response.getAuthenticatorData()),
        clientDataJson: toText(response.clientDataJSON),
        transports: response.getTransports ? response.getTransports() : [],
    };
}

export async function get(optionsJson) {
    const options = JSON.parse(optionsJson);
    options.challenge = toBytes(options.challenge);
    options.allowCredentials = withIds(options.allowCredentials);

    const credential = await navigator.credentials.get({ publicKey: options });
    const response = credential.response;
    return {
        credentialId: credential.id,
        authenticatorData: toText(response.authenticatorData),
        clientDataJson: toText(response.clientDataJSON),
        signature: toText(response.signature),
        userHandle: response.userHandle ? toText(response.userHandle) : null,
    };
}

async function verifyMfa(form, button, error) {
    error.hidden = true;
    button.disabled = true;
    try {
        const options = await fetch(form.dataset.passkeyOptions, {
            method: "POST",
            body: new FormData(form),
            credentials: "same-origin",
        });
        if (!options.ok) {
            throw new Error();
        }

        const assertion = await get(await options.text());
        form.querySelector("[name=PasskeyAssertionJson]").value = JSON.stringify(assertion);
        form.submit();
    } catch {
        error.hidden = false;
        button.disabled = false;
    }
}

document.querySelectorAll("[data-passkey-mfa]").forEach((form) => {
    const button = form.querySelector("[data-passkey-button]");
    const error = form.querySelector("[data-passkey-error]");
    if (!isSupported()) {
        button.hidden = true;
        return;
    }
    button.addEventListener("click", () => verifyMfa(form, button, error));
});
