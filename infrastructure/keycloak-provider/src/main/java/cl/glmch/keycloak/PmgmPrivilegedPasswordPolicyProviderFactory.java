package cl.glmch.keycloak;

import org.keycloak.Config;
import org.keycloak.models.KeycloakSession;
import org.keycloak.models.KeycloakSessionFactory;
import org.keycloak.policy.PasswordPolicyProvider;
import org.keycloak.policy.PasswordPolicyProviderFactory;

public final class PmgmPrivilegedPasswordPolicyProviderFactory implements PasswordPolicyProviderFactory {
    public static final String ID = "pmgm-privileged";

    @Override
    public PasswordPolicyProvider create(KeycloakSession session) {
        return new PmgmPrivilegedPasswordPolicyProvider();
    }

    @Override
    public void init(Config.Scope config) {
    }

    @Override
    public void postInit(KeycloakSessionFactory factory) {
    }

    @Override
    public void close() {
    }

    @Override
    public String getId() {
        return ID;
    }

    @Override
    public String getDisplayName() {
        return "PMGM privileged password policy";
    }

    @Override
    public String getConfigType() {
        return PasswordPolicyProvider.INT_CONFIG_TYPE;
    }

    @Override
    public String getDefaultConfigValue() {
        return "14";
    }

    @Override
    public boolean isMultiplSupported() {
        return false;
    }
}
