<template>
  <fieldset class="mb-4">
    <legend class="fs-6 fw-bold">評價</legend>
    <div v-for="stars in [5, 4, 3, 2, 1]" :key="stars" class="form-check mb-1">
      <input :id="`stars-${stars}`" v-model="selected" class="form-check-input" type="checkbox" :value="stars" />
      <label class="form-check-label" :for="`stars-${stars}`"><StarRating :rating="stars" /></label>
    </div>
  </fieldset>
</template>

<script setup>
import StarRating from '@/components/modules/prod/common/StarRating.vue'

/** 勾選的星等，可以複選 */
const selected = defineModel({ type: Array, required: true })
</script>
