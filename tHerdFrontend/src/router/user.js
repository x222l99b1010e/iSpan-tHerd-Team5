// standalone：自成一頁，不放在有頁首、頁尾的 Layout 裡
export default [
  {
    path: '/user/login',
    name: 'userlogin',
    component: () => import('@/pages/modules/user/UserLogin.vue'),
    meta: { title: '登入', standalone: true },
  },
  {
    path: '/user/login/callback',
    name: 'userlogincallback',
    component: () => import('@/pages/modules/user/UserLoginCallback.vue'),
    meta: { title: 'Google 登入', standalone: true },
  },
  {
    path: '/user/register',
    name: 'userregister',
    component: () => import('@/pages/modules/user/UserRegister.vue'),
    meta: { title: '註冊', standalone: true },
  },
  {
    path: '/user/confirm-email',
    name: 'userconfirmemail',
    component: () => import('@/pages/modules/user/ConfirmEmail.vue'),
    meta: { title: '信箱驗證', standalone: true },
  },
  {
    path: '/user/forgot',
    name: 'userforgot',
    component: () => import('@/pages/modules/user/ForgotPassword.vue'),
    meta: { title: '忘記密碼', standalone: true },
  },
  {
    path: '/user/reset-password',
    name: 'userresetpassword',
    component: () => import('@/pages/modules/user/ResetPassword.vue'),
    meta: { title: '設定新密碼', standalone: true },
  },
  {
    path: '/user/me',
    name: 'userme',
    component: () => import('@/pages/modules/user/UserMe.vue'),
    meta: { title: '我的帳戶', requiresAuth: true },
  },
  {
    path: '/user/security/2fa',
    name: 'twostep',
    component: () => import('@/pages/modules/user/UserTwoStep.vue'),
    meta: { title: '兩步驟驗證', requiresAuth: true },
  },
  {
    path: '/user/account',
    name: 'account',
    component: () => import('@/pages/modules/user/AccountInfo.vue'),
    meta: { title: '帳號資訊', requiresAuth: true },
  },
  {
    path: '/user/rewards',
    name: 'rewards',
    component: () => import('@/pages/modules/user/UserRewards.vue'),
    meta: { title: '我的優惠券', requiresAuth: true },
  },
  {
    path: '/user/favorites',
    name: 'user-favorites',
    component: () => import('@/pages/modules/user/UserFavorites.vue'),
    meta: { title: '我的最愛', requiresAuth: true },
  },
]
