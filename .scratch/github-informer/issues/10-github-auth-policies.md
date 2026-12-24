# GitHub authentication under 2FA/SSO and org token policies

Type: research
Status: resolved
Part of: [GitHub Informer map](../map.md)

## Question

Given that interactive GitHub sign-in in this organization requires 2FA, which non-interactive credential can the dashboard and digest host actually use, and what must org/enterprise owners approve?

Known fact: GitHub usernames in this org carry an `_<shortcode>` suffix matching the AD domain, which suggests **GitHub Enterprise Managed Users (EMU)** with sign-in and MFA handled by the identity provider. Verify what that implies.

- **EMU**: how it is recognised. Can managed users create fine-grained / classic PATs? Who can create and install a GitHub App (enterprise vs org owner)? Can an App owned by the org be installed on selected repos only?
- **2FA / IdP MFA**: confirm tokens (PATs, App installation tokens) are never subject to interactive 2FA, and what happens to a PAT when the owning user is suspended or deprovisioned by the IdP.
- **SAML/OIDC SSO**: do PATs need SSO authorization? Does SSO apply to GitHub App installation tokens?
- **Org/enterprise token policies**: blocking classic PATs, requiring approval for fine-grained PATs, maximum PAT lifetime, restricting who may install GitHub Apps. How a user can see which policies are in force (UI path or API).
- The AD account running the IIS app pool plays no part in GitHub auth. Confirm, and note the usual Windows options for protecting the GitHub secret it reads (DPAPI, certificate store, etc.) as input to the credential-storage fog.

End with: what to ask the org/enterprise owners, and which identity options survive each likely policy combination. Cite primary sources (docs.github.com).


## Answer

Full findings: `research/github-auth-policies.md` on branch `research/github-auth-policies` (commit `74e1b81`; throwaway branch, never merged).

- **EMU**: the `_<shortcode>` suffix is the EMU naming scheme. Confirm it by checking that sign-in goes through "Sign in with your identity provider" and that the account has no GitHub password/2FA settings.
- **MFA**: never applies to tokens, only to interactive IdP sign-in.
- **GitHub App**: an org owner creates/installs it; it can be limited to selected repos only.
  - Survives staff departures.
  - Exempt from Entra Conditional Access IP checks.
  - 15,000 REST requests/h.
  - Only blocked if owners refuse to install Apps.
- **PATs**:
  - A personal PAT dies when its owner is suspended in the IdP, and is deleted on hard deprovisioning.
  - Under Entra Conditional Access, every PAT use is checked against IP conditions.
  - Fine-grained PATs need owner approval by default and expire within 366 days. Classic PATs can be blocked.
  - An EMU service account must be created in the IdP and provisioned via SCIM.
- **IIS app pool AD account**: plays no part in GitHub auth; it only needs to read the stored secret (DPAPI, certificate store, file ACL, or a vault).
- **Unverified**: whether a service account consumes a seat, and whether a fine-grained PAT reaches *internal* repos (the docs conflict; test with one).

**Questions for org/enterprise owners**:
1. EMU on github.com or GHE.com? API host? SAML or OIDC?
2. Entra Conditional Access with IP conditions, or a GitHub IP allow list? Can the server's egress IPs be added?
3. Will an owner create (or delegate App-manager rights for) an org-owned App with 4 read-only permissions, installed on the ~25 repos only?
4. Who holds and rotates the App private key?
5. Are classic PATs allowed?
6. Are fine-grained PATs allowed, and is approval required (by whom)?
7. What is the maximum PAT lifetime?
8. Are repo admins prevented from installing Apps, and is there an App review process?
9. Can a service account be provisioned, with what role, and is it exempt from IP/lifetime limits?
10. Are any Watched Repos internal or in another org?
11. Are all Alert Families enabled on the Watched Repos (GHEC + Advanced Security)?

**Survival matrix** (✅ works · ⚠️ works with conditions · ❌ blocked):

| Policy | App | FG PAT (person) | FG PAT (svc acct) | Classic |
|---|---|---|---|---|
| Defaults | ✅ owner installs | ⚠️ approval, breaks on departure | ⚠️ approval | ⚠️ |
| Classic blocked | ✅ | ⚠️ | ⚠️ | ❌ |
| Fine-grained blocked | ✅ | ❌ | ❌ | ⚠️ |
| All PATs blocked | ✅ | ❌ | ❌ | ❌ |
| Approvals refused | ✅ | ❌ | ❌ | ⚠️ |
| Short lifetime | ✅ | ⚠️ MFA rotation | ⚠️ | ⚠️ |
| Entra IP conditions | ✅ exempt | ⚠️ IP must pass | ⚠️ exempt/allow IP | ⚠️ |
| GitHub IP allow list | ⚠️ add IP | ⚠️ | ⚠️ | ⚠️ |
| No new Apps allowed | ❌ | ⚠️ | ⚠️ | ⚠️ |
| No service account | ✅ | ⚠️ | ❌ | ⚠️ |

**Recommendation**: GitHub App by default.
