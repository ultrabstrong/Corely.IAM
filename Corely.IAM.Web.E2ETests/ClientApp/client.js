(async function () {
    const result = document.getElementById('result');
    const origin = window.location.origin;
    const manager = new oidc.UserManager({
        authority: origin,
        client_id: 'corely-iam-test-app',
        redirect_uri: origin + '/callback',
        response_type: 'code',
        scope: 'openid profile email',
        loadUserInfo: true,
        userStore: new oidc.WebStorageStateStore({ store: window.localStorage }),
    });

    try {
        if (!new URLSearchParams(window.location.search).has('code')) {
            await manager.signinRedirect();
            return;
        }

        const user = await manager.signinRedirectCallback();
        const renewed = await manager.signinSilent();
        const signOut = await fetch('/api/auth/signout', {
            method: 'POST',
            headers: { Authorization: 'Bearer ' + renewed.access_token },
        });
        const afterSignOut = await fetch('/oauth/userinfo', {
            headers: { Authorization: 'Bearer ' + renewed.access_token },
        });

        result.textContent = JSON.stringify({
            sub: user.profile.sub,
            email: user.profile.email,
            username: user.profile.preferred_username,
            hasIdToken: !!user.id_token,
            hasRefreshToken: !!user.refresh_token,
            renewed: renewed.access_token !== user.access_token,
            signOut: signOut.status,
            userInfoAfterSignOut: afterSignOut.status,
        });
    } catch (error) {
        result.textContent = 'error: ' + error.message;
    }
})();
