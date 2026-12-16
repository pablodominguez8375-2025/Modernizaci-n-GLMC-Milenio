package cl.glmch.keycloak;

import java.util.Set;
import org.keycloak.models.RealmModel;
import org.keycloak.models.RoleModel;
import org.keycloak.models.UserModel;
import org.keycloak.policy.PasswordPolicyConfigException;
import org.keycloak.policy.PasswordPolicyProvider;
import org.keycloak.policy.PolicyError;

/**
 * Keeps the realm policy friendly for members while requiring the historical
 * strong policy for the platform Master and managed support accounts.
 */
public final class PmgmPrivilegedPasswordPolicyProvider implements PasswordPolicyProvider {
    private static final Set<String> PRIVILEGED_ROLES = Set.of(
            "platform_superadmin",
            "grand_lodge_admin");
    @Override
    public PolicyError validate(RealmModel realm, UserModel user, String password) {
        if (!requiresStrongPolicy(user)) {
            return null;
        }
        int minimumLength = minimumLength(realm);
        if (password == null || password.length() < minimumLength) {
            return new PolicyError("pmgmPrivilegedPasswordLength", minimumLength);
        }
        if (!password.chars().anyMatch(Character::isUpperCase)
                || !password.chars().anyMatch(Character::isLowerCase)
                || !password.chars().anyMatch(Character::isDigit)
                || password.chars().allMatch(Character::isLetterOrDigit)) {
            return new PolicyError("pmgmPrivilegedPasswordComplexity");
        }
        return null;
    }

    @Override
    public PolicyError validate(String user, String password) {
        // Keycloak uses the UserModel overload for account changes. Without a
        // resolved identity, the realm-wide length(8) policy remains the
        // fail-safe baseline and this provider cannot classify privilege.
        return null;
    }

    private boolean requiresStrongPolicy(UserModel user) {
        if (user == null) {
            return false;
        }
        if ("superuser".equalsIgnoreCase(user.getFirstAttribute("pmgm_account_kind"))) {
            return true;
        }
        return user.getRoleMappingsStream()
                .map(RoleModel::getName)
                .anyMatch(PRIVILEGED_ROLES::contains);
    }

    @Override
    public Object parseConfig(String value) {
        try {
            int minimumLength = Integer.parseInt(value);
            if (minimumLength < 14) {
                throw new PasswordPolicyConfigException(
                        "pmgm-privileged minimum length must be at least 14");
            }
            return minimumLength;
        } catch (NumberFormatException ex) {
            throw new PasswordPolicyConfigException(
                    "pmgm-privileged requires a numeric minimum length", ex);
        }
    }

    private int minimumLength(RealmModel realm) {
        Object configured = realm.getPasswordPolicy().getPolicyConfig(
                PmgmPrivilegedPasswordPolicyProviderFactory.ID);
        return configured instanceof Integer length ? length : 14;
    }

    @Override
    public void close() {
    }
}
